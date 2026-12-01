namespace BeatTheBug.Enemies;

/// <summary>Mid-sized bug with axe-blade hands. Sheds and commands its own molts.</summary>
public partial class MidBug : MoltMasterBug
{
    protected override string StatsId => "mid_bug";
    protected override BugLook Look => new() { AxeHands = true };

    protected override void UpdateSpecial(float dt) => TryShed(dt);
}
