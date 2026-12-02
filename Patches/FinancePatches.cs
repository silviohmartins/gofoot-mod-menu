using System;
using Godot;
using HarmonyLib;
using SysDict = System.Collections.Generic.Dictionary<string, Godot.Variant>;
using GDict = Godot.Collections.Dictionary<string, Godot.Variant>;

namespace GoFootModMenu.Patches;

[HarmonyPatch(typeof(FinanceService), nameof(FinanceService.HasEnough), new[] { typeof(string), typeof(long) })]
internal static class FinanceHasEnoughByIdPatch
{
    private static bool Prefix(string teamId, ref bool __result)
    {
        if (!ModConfig.Current.InfiniteMoney || !ModContext.CanUseMod())
        {
            return true;
        }
        if (!ModContext.IsHumanTeamId(teamId))
        {
            return true;
        }
        __result = true;
        return false;
    }
}

[HarmonyPatch(typeof(FinanceService), nameof(FinanceService.HasEnough), new[] { typeof(GDict), typeof(long) })]
internal static class FinanceHasEnoughByDictPatch
{
    private static bool Prefix(GDict team, ref bool __result)
    {
        if (!ModConfig.Current.InfiniteMoney || !ModContext.CanUseMod())
        {
            return true;
        }
        if (!ModContext.IsHumanTeamDict(team))
        {
            return true;
        }
        __result = true;
        return false;
    }
}

[HarmonyPatch(typeof(FinanceService), nameof(FinanceService.Debit), new[] { typeof(GDict), typeof(long), typeof(FinanceCategory), typeof(Variant) })]
internal static class FinanceDebitPatch
{
    private static bool Prefix(GDict team, ref bool __result)
    {
        if (!ModConfig.Current.InfiniteMoney || !ModContext.CanUseMod())
        {
            return true;
        }
        if (!ModContext.IsHumanTeamDict(team))
        {
            return true;
        }
        __result = true;
        return false;
    }
}

[HarmonyPatch(typeof(FinanceService), nameof(FinanceService.ForceDebit))]
internal static class FinanceForceDebitPatch
{
    private static bool Prefix(GDict team, ref bool __result)
    {
        if (!ModConfig.Current.InfiniteMoney || !ModContext.CanUseMod())
        {
            return true;
        }
        if (!ModContext.IsHumanTeamDict(team))
        {
            return true;
        }
        __result = true;
        return false;
    }
}

[HarmonyPatch(typeof(FinanceService), nameof(FinanceService.Transfer))]
internal static class FinanceTransferPatch
{
    private static bool Prefix(
        GDict fromTeam,
        GDict toTeam,
        long amount,
        FinanceCategory sellerCategory,
        Variant reason,
        ref bool __result)
    {
        if (!ModConfig.Current.InfiniteMoney || !ModContext.CanUseMod())
        {
            return true;
        }
        if (fromTeam == null || toTeam == null || amount < 0 || !ModContext.IsHumanTeamDict(toTeam))
        {
            return true;
        }

        // Em FinanceService.Transfer, toTeam paga e fromTeam recebe o pagamento.
        FinanceService.Credit(fromTeam, amount, sellerCategory, reason);
        if (toTeam.TryGetValue("id", out Variant idVar))
        {
            FinanceService.AnnounceBalance(idVar.AsString(), FinanceService.GetBalance(toTeam));
        }

        __result = true;
        return false;
    }
}

[HarmonyPatch(typeof(SponsorService), nameof(SponsorService.TryRenewContract))]
internal static class SponsorRenewalPatch
{
    private static bool Prefix(
        SysDict saveData,
        string teamId,
        long proposedValue,
        ref string message,
        ref double chance,
        ref bool __result)
    {
        if (!ModConfig.Current.SponsorAlwaysAccept || !ModContext.CanUseMod())
        {
            return true;
        }
        if (saveData == null || proposedValue <= 0 || !HumanCoachService.IsHumanTeam(saveData, teamId))
        {
            return true;
        }

        if (!SponsorService.BuildIndex(saveData).TryGet(teamId, out GDict mapping))
        {
            return true;
        }

        mapping["value"] = proposedValue;
        mapping["signed_date"] = ModContext.GetCurrentDate(saveData);
        mapping["contract_months"] = 12;
        mapping["last_renewal_attempt_month"] = string.Empty;
        message = "Renovação aceita. O novo contrato vale por 12 meses.";
        chance = 1.0;
        __result = true;
        return false;
    }
}
