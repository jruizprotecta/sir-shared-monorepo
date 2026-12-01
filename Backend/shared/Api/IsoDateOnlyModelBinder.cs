using System.Globalization;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace SIR.Api.Common;

internal sealed class IsoDateOnlyModelBinderProvider : IModelBinderProvider
{

    /// <summary>
    /// Devuelve el binder para <see cref="DateOnly"/> o nulo para otros tipos.
    /// </summary>
    /// <param name="context">Contexto del proveedor.</param>
    /// <returns>Binder o nulo.</returns>
    public IModelBinder? GetBinder(ModelBinderProviderContext context) =>
        context.Metadata.UnderlyingOrModelType == typeof(DateOnly)
            ? new IsoDateOnlyModelBinder(context.Metadata.IsReferenceOrNullableType)
            : null;
}

internal sealed class IsoDateOnlyModelBinder(bool allowNull) : IModelBinder
{

    /// <summary>
    /// Interpreta el valor recibido y registra un error de modelo si no cumple el formato.
    /// </summary>
    /// <param name="bindingContext">Contexto del binding.</param>
    /// <returns>Tarea completada.</returns>
    public Task BindModelAsync(ModelBindingContext bindingContext)
    {
        var valueResult = bindingContext.ValueProvider.GetValue(bindingContext.ModelName);
        if (valueResult == ValueProviderResult.None) return Task.CompletedTask;

        bindingContext.ModelState.SetModelValue(bindingContext.ModelName, valueResult);
        var raw = valueResult.FirstValue;
        if (string.IsNullOrEmpty(raw))
        {
            if (allowNull) bindingContext.Result = ModelBindingResult.Success(null);
            else bindingContext.ModelState.TryAddModelError(bindingContext.ModelName, "La fecha es obligatoria.");
            return Task.CompletedTask;
        }

        if (DateOnly.TryParseExact(raw, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
        {
            bindingContext.Result = ModelBindingResult.Success(date);
            return Task.CompletedTask;
        }

        bindingContext.ModelState.TryAddModelError(
            bindingContext.ModelName, $"El atributo {bindingContext.FieldName} debe tener formato YYYY-MM-DD.");
        return Task.CompletedTask;
    }
}
