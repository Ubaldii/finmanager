namespace FinancialManagement.Services;

// Scoring a momentum inverso: più il prezzo è sotto la propria media mobile, più peso riceve.
public static class PacScoring
{
    // Distanza del prezzo dalla media delle chiusure, in deviazioni standard (negativa = sotto la media).
    // Null se le chiusure sono meno di due o non hanno variabilità.
    public static (decimal Average, decimal Distance)? Distance(IReadOnlyCollection<decimal> closes, decimal price)
    {
        if (closes.Count < 2) return null;

        var average = closes.Average();
        var variance = closes.Sum(c => (double)((c - average) * (c - average))) / (closes.Count - 1);
        var stdDev = Math.Sqrt(variance);
        if (stdDev <= 0) return null;

        return (average, (decimal)((double)(price - average) / stdDev));
    }

    // Pesi in percentuale, proporzionali a quanto ogni ETF è sotto la media: chi è sopra la media prende 0.
    // Nessun numero fisso di ETF: entrano tutti quelli sotto la media. Tutti 0 se nessuno lo è.
    // La somma fa esattamente 100: i decimi persi nell'arrotondamento vanno all'ETF con il peso più alto.
    public static List<decimal> Weights(IReadOnlyList<decimal?> distances)
    {
        var scores = distances.Select(d => d is < 0 ? -d.Value : 0m).ToList();
        var total = scores.Sum();
        if (total <= 0) return scores;

        var weights = scores.Select(s => Math.Floor(s / total * 1000) / 10).ToList();
        weights[weights.IndexOf(weights.Max())] += 100 - weights.Sum();
        return weights;
    }
}
