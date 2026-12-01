namespace SIR.SharedKernel.Exceptions;

public sealed class DependencyUnavailableException(string dependency, string detail, Exception? inner = null)
    : Exception($"Dependencia '{dependency}' no disponible: {detail}", inner)
{
    public string Dependency { get; } = dependency;
}

public sealed class DependencyTimeoutException(string dependency, string detail, Exception? inner = null)
    : Exception($"Dependencia '{dependency}' sin respuesta: {detail}", inner)
{
    public string Dependency { get; } = dependency;
}
