using Dalamud.Game.ClientState.Objects.Types;
using Dalamud.Game.ClientState.Party;
using Dalamud.Plugin.Services;

namespace DualTankWatch;

internal sealed class TankMonitorService(IPartyList partyList, Configuration configuration)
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

    public IPartyMember? ResolveMonitoredMember(IGameObject? focusTarget)
    {
        var members = PartyMembers();
        if (configuration.AutoSelectOtherTank)
        {
            var tanks = members.Where(IsTank).Take(2).ToList();
            if (focusTarget is not null)
                return tanks.FirstOrDefault(member => member.EntityId != focusTarget.EntityId);
            return tanks.FirstOrDefault();
        }

        return ResolveManual(members, configuration.MonitoredContentId);
    }

    public static bool IsTank(IPartyMember member)
        => member.ClassJob.TryGetValue(out var job) && job.Role == 1;

    public static byte ShieldPercent(IPartyMember member)
        => member.GameObject is ICharacter character ? character.ShieldPercentage : (byte)0;

    private static IPartyMember? ResolveManual(IEnumerable<IPartyMember> members, ulong contentId)
        => contentId == 0 ? null : members.FirstOrDefault(member => member.ContentId == contentId);
}
