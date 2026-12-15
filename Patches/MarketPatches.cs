using System;
using HarmonyLib;
using SysDict = System.Collections.Generic.Dictionary<string, Godot.Variant>;
using GDict = Godot.Collections.Dictionary<string, Godot.Variant>;

namespace GoFootModMenu.Patches;

[HarmonyPatch(typeof(TransferWindowRules), nameof(TransferWindowRules.IsOpen))]
internal static class TransferWindowOpenPatch
{
    private static void Postfix(ref bool __result)
    {
        if (ModConfig.Current.WindowAlwaysOpen && ModContext.CanUseMod())
        {
            __result = true;
        }
    }
}

[HarmonyPatch(typeof(TransferNegotiationService), nameof(TransferNegotiationService.GetPlayerRefusal))]
internal static class TransferPlayerRefusalPatch
{
    private static bool Prefix(GDict buyer, ref string __result)
    {
        if (!ModConfig.Current.PlayersNeverRefuse || !ModContext.CanUseMod())
        {
            return true;
        }
        if (!ModContext.IsHumanTeamDict(buyer))
        {
            return true;
        }

        __result = string.Empty;
        return false;
    }
}

[HarmonyPatch(typeof(TransferNegotiationService), nameof(TransferNegotiationService.RefusesDestination))]
internal static class TransferDestinationRefusalPatch
{
    private static bool Prefix(ref bool __result)
    {
        if (!ModConfig.Current.PlayersNeverRefuse || !ModContext.CanUseMod())
        {
            return true;
        }

        __result = false;
        return false;
    }
}

[HarmonyPatch(typeof(TransferNegotiationService), "IsUntouchable")]
internal static class TransferUntouchablePatch
{
    private static bool Prefix(GDict buyer, ref bool __result)
    {
        if (!ModConfig.Current.PlayersNeverRefuse || !ModContext.CanUseMod())
        {
            return true;
        }
        if (!ModContext.IsHumanTeamDict(buyer))
        {
            return true;
        }

        __result = false;
        return false;
    }
}

[HarmonyPatch(typeof(TransferNegotiationService), nameof(TransferNegotiationService.CalculateAskingPrice))]
internal static class TransferAskingPricePatch
{
    private static void Postfix(ref long __result)
    {
        if (ModConfig.Current.DiscountAskingPrice && ModContext.CanUseMod())
        {
            __result = Math.Max(1000L, __result / 10L);
        }
    }
}

[HarmonyPatch(typeof(ContractNegotiationRules), nameof(ContractNegotiationRules.Evaluate))]
internal static class ContractEvaluatePatch
{
    private static void Postfix(int years, long offer, ref ContractTerms __result)
    {
        if (ModConfig.Current.AlwaysAcceptContracts && ModContext.CanUseMod() && offer > 0L)
        {
            __result = new ContractTerms(offer, Math.Clamp(years, 1, 5), ContractCounterReason.None);
        }
    }
}

[HarmonyPatch(typeof(LoanService), nameof(LoanService.CanReceiveAnotherLoan))]
internal static class LoanLimitPatch
{
    private static bool Prefix(SysDict saveData, string teamId, ref bool __result)
    {
        if (!ModConfig.Current.UnlimitedLoans || !ModContext.CanUseMod())
        {
            return true;
        }
        if (!HumanCoachService.IsHumanTeam(saveData, teamId))
        {
            return true;
        }

        __result = true;
        return false;
    }
}

[HarmonyPatch(typeof(LoanService), nameof(LoanService.CanOfferAnotherOutgoingLoan))]
internal static class LoanOutgoingLimitPatch
{
    private static bool Prefix(SysDict saveData, string teamId, ref bool __result)
    {
        if (!ModConfig.Current.UnlimitedLoans || !ModContext.CanUseMod())
        {
            return true;
        }
        if (!HumanCoachService.IsHumanTeam(saveData, teamId))
        {
            return true;
        }

        __result = true;
        return false;
    }
}
