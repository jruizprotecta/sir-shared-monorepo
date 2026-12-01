using SIR.SharedKernel.Results;

namespace SIR.Application.Common.Messaging;

// CQRS ligero sin MediatR: los handlers se registran con AddSIRHandlers(assembly) y el controlador los recibe por DI.

public interface IQuery<TResult>;

public interface ICommand;

public interface ICommand<TResult>;

public interface IQueryHandler<in TQuery, TResult> where TQuery : IQuery<TResult>
{

    /// <summary>
    /// Procesa la consulta y comunica los errores esperados mediante un resultado.
    /// </summary>
    /// <param name="query">Datos de la consulta.</param>
    /// <param name="cancellationToken">Señal de cancelación de la operación.</param>
    /// <returns>Resultado con valor o error controlado.</returns>
    Task<Result<TResult>> HandleAsync(TQuery query, CancellationToken cancellationToken);
}

public interface ICommandHandler<in TCommand> where TCommand : ICommand
{

    /// <summary>
    /// Procesa el comando y comunica los errores esperados mediante un resultado.
    /// </summary>
    /// <param name="command">Datos del comando.</param>
    /// <param name="cancellationToken">Señal de cancelación de la operación.</param>
    /// <returns>Resultado exitoso o error controlado.</returns>
    Task<Result> HandleAsync(TCommand command, CancellationToken cancellationToken);
}

public interface ICommandHandler<in TCommand, TResult> where TCommand : ICommand<TResult>
{

    /// <summary>
    /// Procesa el comando y comunica los errores esperados mediante un resultado.
    /// </summary>
    /// <param name="command">Datos del comando.</param>
    /// <param name="cancellationToken">Señal de cancelación de la operación.</param>
    /// <returns>Resultado con valor o error controlado.</returns>
    Task<Result<TResult>> HandleAsync(TCommand command, CancellationToken cancellationToken);
}
