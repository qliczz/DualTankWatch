using Dalamud.Game.ClientState.Objects.Types;
using Dalamud.Game.ClientState.Objects.SubKinds;
using Dalamud.Game.ClientState.Party;
using Dalamud.Game.ClientState.Statuses;
using Dalamud.Plugin.Services;

namespace DualTankWatch;

internal sealed record MonitoredTarget(
    string Name,
    string Job,
    uint EntityId,
    IGameObject? GameObject,
    uint CurrentHp,
    uint MaxHp,
    byte ShieldPercent,
    IReadOnlyList<IStatus> Statuses);

internal sealed class TankMonitorService(
    IPartyList partyList,
    IObjectTable objectTable,
    Configuration configuration)
{
    public IReadOnlyList<IPartyMember> PartyMembers()
        => partyList.Where(member => member is not null).ToList();

    public IPartyMember? FindPartyMember(ulong contentId, ulong entityId)
    {
        var members = PartyMembers();
        if (contentId != 0)
        {
            var byContentId = members.FirstOrDefault(member => member.ContentId == contentId);
            if (byContentId is not null)
                return byContentId;
        }

        return entityId == 0
            ? null
            : members.FirstOrDefault(member => member.EntityId == entityId);
    }

    public MonitoredTarget? ResolveMonitoredTarget(IGameObject? focusTarget)
    {
        var members = PartyMembers();
        if (configuration.AutoSelectOtherTank)
        {
            var tanks = members.Where(IsTank).Take(2).ToList();
            if (focusTarget is not null)
                return ToTarget(tanks.FirstOrDefault(member => member.EntityId != focusTarget.EntityId));
            return ToTarget(tanks.FirstOrDefault());
        }

        var partyMember = ResolveManualPartyMember(members);
        if (partyMember is not null)
            return ToTarget(partyMember);

        var player = ResolveManualPlayer();
        return player is null ? null : ToTarget(player);
    }

    public void SetManualTarget(IPartyMember member)
    {
        configuration.AutoSelectOtherTank = false;
        configuration.MonitoredContentId = member.ContentId;
        configuration.MonitoredObjectId = member.GameObject?.GameObjectId ?? member.EntityId;
        configuration.MonitoredName = member.Name.TextValue;
        configuration.MonitoredHomeWorldId = member.World.RowId;
        configuration.Save();
    }

    public void SetManualTarget(IPlayerCharacter player, ulong contentId = 0)
    {
        configuration.AutoSelectOtherTank = false;
        configuration.MonitoredContentId = contentId;
        configuration.MonitoredObjectId = player.GameObjectId;
        configuration.MonitoredName = player.Name.TextValue;
        configuration.MonitoredHomeWorldId = player.HomeWorld.RowId;
        configuration.Save();
    }

    public void ClearManualTarget()
    {
        configuration.MonitoredContentId = 0;
        configuration.MonitoredObjectId = 0;
        configuration.MonitoredName = string.Empty;
        configuration.MonitoredHomeWorldId = 0;
        configuration.Save();
    }

    public bool IsManualTarget(IPartyMember member)
        => !configuration.AutoSelectOtherTank
           && ((configuration.MonitoredContentId != 0 && configuration.MonitoredContentId == member.ContentId)
               || MatchesIdentity(member.GameObject?.GameObjectId ?? member.EntityId, member.Name.TextValue, member.World.RowId));

    public bool IsManualTarget(IPlayerCharacter player, ulong contentId = 0)
        => !configuration.AutoSelectOtherTank
           && ((contentId != 0 && configuration.MonitoredContentId == contentId)
               || MatchesIdentity(player.GameObjectId, player.Name.TextValue, player.HomeWorld.RowId));

    public string ManualTargetLabel()
    {
        var member = ResolveManualPartyMember(PartyMembers());
        if (member is not null)
            return MemberLabel(member.Name.TextValue, member.ClassJob.TryGetValue(out var job) ? job.Abbreviation.ToString() : "?");

        var player = ResolveManualPlayer();
        if (player is not null)
            return MemberLabel(player.Name.TextValue, player.ClassJob.TryGetValue(out var job) ? job.Abbreviation.ToString() : "?");

        return string.IsNullOrWhiteSpace(configuration.MonitoredName)
            ? "未指定"
            : $"{configuration.MonitoredName}（当前不在可读取范围）";
    }

    public string DescribeResolution(IGameObject? focusTarget)
    {
        var members = PartyMembers();
        if (configuration.AutoSelectOtherTank)
        {
            var tanks = members.Where(IsTank).Take(2).ToList();
            var selected = focusTarget is null
                ? tanks.FirstOrDefault()
                : tanks.FirstOrDefault(member => member.EntityId != focusTarget.EntityId);
            return selected is null
                ? $"失败：自动模式未找到候选坦克（小队人数={members.Count}，坦克数={tanks.Count}）"
                : $"成功：自动坦克 {selected.Name.TextValue}，Entity={selected.EntityId}";
        }

        var partyMember = ResolveManualPartyMember(members);
        if (partyMember is not null)
            return $"成功：通过小队身份解析 {partyMember.Name.TextValue}，Entity={partyMember.EntityId}";

        if (configuration.MonitoredObjectId != 0
            && objectTable.SearchById(configuration.MonitoredObjectId) is IPlayerCharacter byObjectId)
            return $"成功：通过对象 ID 解析 {byObjectId.Name.TextValue}，Entity={byObjectId.EntityId}";

        var byIdentity = ResolveManualPlayer();
        return byIdentity is null
            ? $"失败：对象表中找不到保存的玩家（可见战斗角色={objectTable.PlayerObjects.Count()}）"
            : $"成功：通过姓名和服务器解析 {byIdentity.Name.TextValue}，Entity={byIdentity.EntityId}";
    }

    public static bool IsTank(IPartyMember member)
        => member.ClassJob.TryGetValue(out var job) && job.Role == 1;

    private IPartyMember? ResolveManualPartyMember(IEnumerable<IPartyMember> members)
    {
        if (configuration.MonitoredContentId != 0)
        {
            var byContentId = members.FirstOrDefault(member => member.ContentId == configuration.MonitoredContentId);
            if (byContentId is not null)
                return byContentId;
        }

        return members.FirstOrDefault(member =>
            MatchesIdentity(member.GameObject?.GameObjectId ?? member.EntityId, member.Name.TextValue, member.World.RowId));
    }

    private IPlayerCharacter? ResolveManualPlayer()
    {
        if (configuration.MonitoredObjectId != 0
            && objectTable.SearchById(configuration.MonitoredObjectId) is IPlayerCharacter byObjectId)
            return byObjectId;

        if (string.IsNullOrWhiteSpace(configuration.MonitoredName))
            return null;

        return objectTable.PlayerObjects
            .OfType<IPlayerCharacter>()
            .FirstOrDefault(player =>
                string.Equals(player.Name.TextValue, configuration.MonitoredName, StringComparison.Ordinal)
                && (configuration.MonitoredHomeWorldId == 0 || player.HomeWorld.RowId == configuration.MonitoredHomeWorldId));
    }

    private bool MatchesIdentity(ulong objectId, string name, uint homeWorldId)
        => (configuration.MonitoredObjectId != 0 && configuration.MonitoredObjectId == objectId)
           || (!string.IsNullOrWhiteSpace(configuration.MonitoredName)
               && string.Equals(configuration.MonitoredName, name, StringComparison.Ordinal)
               && (configuration.MonitoredHomeWorldId == 0 || configuration.MonitoredHomeWorldId == homeWorldId));

    private static MonitoredTarget? ToTarget(IPartyMember? member)
    {
        if (member is null)
            return null;
        var job = member.ClassJob.TryGetValue(out var classJob) ? classJob.Abbreviation.ToString() : "?";
        return new MonitoredTarget(
            member.Name.TextValue,
            job,
            member.EntityId,
            member.GameObject,
            member.CurrentHP,
            member.MaxHP,
            member.GameObject is ICharacter character ? character.ShieldPercentage : (byte)0,
            member.Statuses.ToList());
    }

    private static MonitoredTarget ToTarget(IPlayerCharacter player)
    {
        var job = player.ClassJob.TryGetValue(out var classJob) ? classJob.Abbreviation.ToString() : "?";
        return new MonitoredTarget(
            player.Name.TextValue,
            job,
            player.EntityId,
            player,
            player.CurrentHp,
            player.MaxHp,
            player.ShieldPercentage,
            player.StatusList.ToList());
    }

    private static string MemberLabel(string name, string job) => $"{name} [{job}]";
}
