namespace FinancialManagement.Services;

// Ripartizione della tranche per peso obiettivo: i soldi nuovi vanno agli ETF sotto il proprio obiettivo.
public static class PacAllocation
{
    // Pesi in percentuale della tranche, proporzionali a quanto manca a ogni ETF per arrivare al proprio obiettivo
    // dopo il versamento: obiettivo × (portafoglio + tranche) − valore della posizione. Chi è già sopra prende 0.
    // Gli obiettivi sono quote del portafoglio (0,30 = 30%). Tutti 0 se non manca niente a nessuno.
    // La somma fa esattamente 100: i decimi persi nell'arrotondamento vanno all'ETF con il peso più alto.
    public static List<decimal> Weights(IReadOnlyList<decimal> values, IReadOnlyList<decimal> targets, decimal tranche)
    {
        var after = values.Sum() + tranche;
        var gaps = values.Select((value, i) => Math.Max(0m, targets[i] * after - value)).ToList();
        var total = gaps.Sum();
        if (total <= 0) return gaps;

        var weights = gaps.Select(g => Math.Floor(g / total * 1000) / 10).ToList();
        weights[weights.IndexOf(weights.Max())] += 100 - weights.Sum();
        return weights;
    }
}
