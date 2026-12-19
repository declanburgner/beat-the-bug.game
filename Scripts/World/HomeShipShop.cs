using BeatTheBug.Core;
using BeatTheBug.Data;

namespace BeatTheBug.World;

public enum HomeShopItem { Fuel, Cells, Shells, Spikes, Rockets, Repair, Melons, Troop, SquirrelBalloon, WhiteBunny, Foxy, Chameleon, Turret }

public static class HomeShipShop
{
    public static bool TryPurchase(GameState state, HomeShopItem item, out string message)
    {
        var (ammo, amount, cost) = item switch
        {
            HomeShopItem.Fuel => ("fuel", 100, 100),
            HomeShopItem.Cells => ("cells", 30, 100),
            HomeShopItem.Shells => ("shells", 12, 100),
            HomeShopItem.Spikes => ("spikes", 10, 100),
            HomeShopItem.Rockets => ("rockets", 2, 100),
            HomeShopItem.Repair => ("", 0, 500),
            HomeShopItem.Melons => ("", 10, 250),
            HomeShopItem.Troop => ("", 1, 1000),
            HomeShopItem.Turret => ("", 1, 500),
            HomeShopItem.SquirrelBalloon => ("", 1, 100),
            HomeShopItem.WhiteBunny or HomeShopItem.Foxy or HomeShopItem.Chameleon => ("", 1, 250),
            _ => throw new System.ArgumentOutOfRangeException(nameof(item)),
        };
        var pet = item switch
        {
            HomeShopItem.WhiteBunny => PetKind.WhiteBunny,
            HomeShopItem.Foxy => PetKind.Foxy,
            HomeShopItem.Chameleon => PetKind.Chameleon,
            _ => PetKind.None,
        };
        string petName = pet == PetKind.WhiteBunny ? "White Bunny" : pet.ToString();
        if (state.RunEnded || state.Score < cost)
        {
            message = $"You need {cost} score for this purchase.";
            return false;
        }
        int reserve = 0;
        if (ammo != "")
        {
            state.Reserve.TryGetValue(ammo, out reserve);
            if (reserve > Database.MaxReserve(ammo) - amount)
            {
                message = $"Not enough reserve space for {amount} {ammo}. No score spent.";
                return false;
            }
        }
        if (item == HomeShopItem.Repair && state.ShipHull >= state.ShipMaxHull)
        {
            message = "Your ship is already fully repaired. No score spent.";
            return false;
        }
        if (item == HomeShopItem.Troop && state.TotalTroops >= Ship.EscortWing.MaxShips)
        {
            message = $"Your squad is full ({Ship.EscortWing.MaxShips} troops). No score spent.";
            return false;
        }
        if (item == HomeShopItem.SquirrelBalloon && state.Cosmetic == CosmeticKind.SquirrelBalloon)
        {
            message = "You already own the squirrel balloon. No score spent.";
            return false;
        }
        if (pet != PetKind.None && state.Pet == pet)
        {
            message = $"You already have {petName}. No score spent.";
            return false;
        }
        state.Score -= cost;
        if (ammo != "")
        {
            state.Reserve[ammo] = reserve + amount;
            message = $"Purchased {amount} {ammo} (-{cost} score).";
        }
        else if (item == HomeShopItem.Repair)
        {
            state.ShipHull = System.Math.Min(state.ShipMaxHull, state.ShipHull + state.ShipMaxHull * 0.5f);
            message = "Ship repaired by up to 50% of maximum hull (-500 score).";
        }
        else if (item == HomeShopItem.Melons)
        {
            state.HealthMelons += amount;
            message = "Purchased 10 health melons (-250 score). Select them with 8.";
        }
        else if (item == HomeShopItem.Turret)
        {
            state.Turrets++;
            message = "Purchased a turret (-500 score). Aim at the ground and press Q to deploy it on a mission.";
        }
        else if (item == HomeShopItem.SquirrelBalloon)
        {
            state.Cosmetic = CosmeticKind.SquirrelBalloon;
            message = "Purchased squirrel balloon (-100 score). Replaces your previous cosmetic and appears in your left hand only at home. Cosmetic only!";
        }
        else if (pet != PetKind.None)
        {
            state.Pet = pet;
            message = $"Purchased {petName} (-250 score). Replaces your previous pet and follows you, even in battle!";
        }
        else
        {
            state.AddTroops((int)StarMap.FactionId.Survivors, amount);
            message = "Hired a human survivor troop (-1000 score). They will fight beside you.";
        }
        return true;
    }
}
