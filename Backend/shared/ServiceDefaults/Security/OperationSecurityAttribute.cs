using Microsoft.AspNetCore.Authorization;

namespace SIR.ServiceDefaults.Security;

[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = false, Inherited = true)]
public sealed class OperationSecurityAttribute : AuthorizeAttribute
{

    /// <summary>
    /// Asocia el permiso y el tipo de operación al endpoint.
    /// </summary>
    /// <param name="scope">Permiso requerido, por ejemplo read:study-certificates.</param>
    /// <param name="isCommand">Verdadero si la operación modifica estado y requiere usuario de auditoría.</param>
    public OperationSecurityAttribute(string scope, bool isCommand = false)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(scope);
        Scope = scope;
        IsCommand = isCommand;
        Policy = scope;
    }

    public string Scope { get; }

    public bool IsCommand { get; }
}
