using System.Linq;
using GoFootLoader.Api;

namespace GoFootModMenu;

public sealed class ModMenuMod : IGoFootMod
{
    private IModContext? _context;

    public void OnLoad(IModContext context)
    {
        _context = context;
        ModLogger.Attach(context.Log);
        ModContext.AttachLoaderContext(context);
        ModConfig.Configure(context.ConfigDirectory, context.ModDirectory);
        ModConfig.Load();

        context.Harmony.PatchAll(typeof(ModMenuMod).Assembly);
        int count = context.Harmony.GetPatchedMethods().Count();
        context.Log.Info($"Harmony.PatchAll concluído com sucesso. Métodos hookados: {count}");
    }

    public void OnGameReady(IModContext context, GameManager gameManager)
    {
        context.RunOnMainThread(() => UI.ModMenuController.EnsureInitialized(gameManager));
    }

    public void OnSessionModeChanged(IModContext context, bool onlineOrRemote)
    {
        context.Log.Info($"Sessão alterada: {(onlineOrRemote ? "online/remota" : "offline")}.");
        UI.ModMenuController.HandleSessionModeChanged(onlineOrRemote);
    }

    public void OnUnload()
    {
        // Patches Harmony são responsabilidade do loader: no encerramento do jogo ele chama
        // OnUnload com unpatch=false de propósito, para não recompilar métodos durante o shutdown.
        ModConfig.Save();
        UI.ModMenuController.Teardown();
        _context = null;
    }
}
