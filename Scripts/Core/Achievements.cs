using BeatTheBug.Player;

namespace BeatTheBug.Core;

public static class Achievements
{
    public const string RoastId = "roast_first_enemy";
    public const string RoastTitle = "Oh, you want smore!?!";
    public const string RoastDescription = "roast your first enemy";

    public static void RecordRoast()
    {
        if (Main.State == null || !Main.State.TryUnlockAchievement(RoastId)) return;
        PlayerHud.Current?.ShowCenter($"ACHIEVEMENT UNLOCKED\n{RoastTitle}\n{RoastDescription}", 5f);
        Main.I.SaveGame(false);
    }
}
