using System.Globalization;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace FinancialManagement.ModelBinding;

// Legge i decimali dei form sia con il punto sia con la virgola (113.85 e 113,85), qualunque sia la lingua del server.
public class DecimalModelBinder : IModelBinder
{
    public Task BindModelAsync(ModelBindingContext bindingContext)
    {
        var result = bindingContext.ValueProvider.GetValue(bindingContext.ModelName);
        if (result == ValueProviderResult.None) return Task.CompletedTask;

        bindingContext.ModelState.SetModelValue(bindingContext.ModelName, result);
        var text = result.FirstValue?.Trim();

        if (string.IsNullOrEmpty(text))
        {
            if (bindingContext.ModelMetadata.IsReferenceOrNullableType)
                bindingContext.Result = ModelBindingResult.Success(null);
            else
                bindingContext.ModelState.TryAddModelError(bindingContext.ModelName, "Valore obbligatorio.");
        }
        else if (TryParse(text, out var value))
            bindingContext.Result = ModelBindingResult.Success(value);
        else
            bindingContext.ModelState.TryAddModelError(bindingContext.ModelName, $"'{text}' non è un numero valido.");

        return Task.CompletedTask;
    }

    public static bool TryParse(string text, out decimal value)
    {
        // Il separatore decimale è l'ultimo tra punto e virgola; l'altro, se c'è, separa le migliaia (1.234,56 o 1,234.56).
        var lastDot = text.LastIndexOf('.');
        var lastComma = text.LastIndexOf(',');
        if (lastDot >= 0 && lastComma >= 0)
            text = text.Replace(lastDot > lastComma ? "," : ".", "");

        return decimal.TryParse(text.Replace(',', '.'), NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint,
            CultureInfo.InvariantCulture, out value);
    }
}

public class DecimalModelBinderProvider : IModelBinderProvider
{
    public IModelBinder? GetBinder(ModelBinderProviderContext context) =>
        context.Metadata.UnderlyingOrModelType == typeof(decimal) ? new DecimalModelBinder() : null;
}
