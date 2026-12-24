namespace POE2Radar.ExpeditionOnly;

internal static class OverlayRouteNotice
{
    internal static string Text(bool preview, bool reposition) => preview
        ? "ROTA ANTERIOR — aguardando recálculo; não posicione bombas pela prévia."
        : reposition ? "ROTA REVISADA: remova e reposicione todos os explosivos." : "";
}
