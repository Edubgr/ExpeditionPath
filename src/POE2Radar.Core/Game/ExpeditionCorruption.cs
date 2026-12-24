namespace POE2Radar.Core.Game;

/// <summary>Farming rules, not a prediction of what the reroll will produce.</summary>
public static class ExpeditionCorruption
{
    public sealed record Advice(bool Suggest,string Reason);
    public static Advice Assess(RuneshapeRecommendation.Choice? best,int holes,double minimum,bool pricesRequired,
        double divineEx,bool knownOffers,bool allBlocked=false,bool alreadyCorrupted=false)
    {
        if(alreadyCorrupted)return new(false,!knownOffers?"Já corrompido: aguardando leitura da receita fixa"
            :allBlocked?"Já corrompido: receita fixa bloqueada; evitar":"Já corrompido: avaliar somente a receita fixa");
        if(minimum<=0)return new(false,"Sugestão de corrupção desativada");
        if(!knownOffers)return new(false,"Receitas não identificadas");
        if(holes is <1 or >16)return new(false,"Slots não confirmados");
        if(allBlocked)return new(true,"Todas as opções contêm runas bloqueadas; rerrolar se disponível");
        if(best is null)return new(false,"Avaliação insuficiente");
        if(best.PriorityBonus>0)return new(false,"Manter: recompensa de prioridade alta");
        if(divineEx>0 && best.Exalted>=divineEx)return new(false,"Manter: recompensa de pelo menos 1 div");
        if(best.GuaranteedRune && best.ConfiguredRuneWeight>=35 && best.RuneWeight>best.RunePenalty)
            return new(false,"Manter: propagação garantida de "+best.Rune);
        if(holes>=7)return new(false,"Manter para o final: 7+ slots");
        if(best.ConfiguredRuneWeight>=35 && best.RuneWeight>best.RunePenalty)
            return new(false,"Manter: runa útil no preset (sem confirmação de propagação)");
        if(best.UnknownRuneCount>0)return new(false,"Aguardar: receitas ambíguas");
        if(pricesRequired && best.UnpricedCount>0)return new(false,"Aguardar: recompensa sem preço");
        if(holes<=5)return new(true,"Até 5 slots sem runa útil: sugerir rerrolagem");
        return best.Score<minimum ? new(true,$"Score {best.Score:0.#} abaixo de {minimum:0.#}: sugerir rerrolagem")
            : new(false,$"Manter: score {best.Score:0.#}");
    }
}
