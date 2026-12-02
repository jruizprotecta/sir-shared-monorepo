using System.Collections.Concurrent;
using Microsoft.Extensions.DependencyInjection;
using SIR.SharedKernel.Results;

namespace SIR.Application.Common.Messaging;

public interface IRequestDispatcher
{

    /// <summary>
    /// Resuelve y ejecuta el handler registrado para la consulta indicada.
    /// </summary>
    /// <typeparam name="TResult">Tipo del resultado de la consulta.</typeparam>
    /// <param name="query">Consulta a ejecutar.</param>
    /// <param name="cancellationToken">Señal de cancelación de la operación.</param>
    /// <returns>Resultado con el valor consultado o error controlado.</returns>
    Task<Result<TResult>> QueryAsync<TResult>(
        IQuery<TResult> query,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Resuelve y ejecuta el handler registrado para el comando sin valor de retorno.
    /// </summary>
    /// <param name="command">Comando a ejecutar.</param>
    /// <param name="cancellationToken">Señal de cancelación de la operación.</param>
    /// <returns>Resultado exitoso o error controlado.</returns>
    Task<Result> SendAsync(
        ICommand command,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Resuelve y ejecuta el handler registrado para el comando con valor de retorno.
    /// </summary>
    /// <typeparam name="TResult">Tipo del valor devuelto por el comando.</typeparam>
    /// <param name="command">Comando a ejecutar.</param>
    /// <param name="cancellationToken">Señal de cancelación de la operación.</param>
    /// <returns>Resultado con el valor devuelto o error controlado.</returns>
    Task<Result<TResult>> SendAsync<TResult>(
        ICommand<TResult> command,
        CancellationToken cancellationToken = default);
}

internal sealed class RequestDispatcher(IServiceProvider serviceProvider) : IRequestDispatcher
{
    private static readonly ConcurrentDictionary<Type, object> QueryWrappers = new();
    private static readonly ConcurrentDictionary<Type, object> CommandWrappers = new();
    private static readonly ConcurrentDictionary<Type, object> CommandResultWrappers = new();

    /// <summary>
    /// Despacha una consulta hacia su <see cref="IQueryHandler{TQuery, TResult}"/> registrado en el ámbito actual.
    /// </summary>
    /// <typeparam name="TResult">Tipo del resultado de la consulta.</typeparam>
    /// <param name="query">Consulta concreta.</param>
    /// <param name="cancellationToken">Señal de cancelación.</param>
    /// <returns>Resultado de la consulta.</returns>
    public Task<Result<TResult>> QueryAsync<TResult>(
        IQuery<TResult> query,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);
        var wrapper = (QueryWrapper<TResult>)QueryWrappers.GetOrAdd(
            query.GetType(),
            static queryType => Activator.CreateInstance(
                typeof(QueryWrapperImpl<,>).MakeGenericType(queryType, typeof(TResult)))!);
        return wrapper.HandleAsync(serviceProvider, query, cancellationToken);
    }

    /// <summary>
    /// Despacha un comando sin resultado hacia su <see cref="ICommandHandler{TCommand}"/> registrado en el ámbito actual.
    /// </summary>
    /// <param name="command">Comando concreto.</param>
    /// <param name="cancellationToken">Señal de cancelación.</param>
    /// <returns>Resultado del comando.</returns>
    public Task<Result> SendAsync(
        ICommand command,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        var wrapper = (CommandWrapper)CommandWrappers.GetOrAdd(
            command.GetType(),
            static commandType => Activator.CreateInstance(
                typeof(CommandWrapperImpl<>).MakeGenericType(commandType))!);
        return wrapper.HandleAsync(serviceProvider, command, cancellationToken);
    }

    /// <summary>
    /// Despacha un comando con resultado hacia su <see cref="ICommandHandler{TCommand, TResult}"/> registrado en el ámbito actual.
    /// </summary>
    /// <typeparam name="TResult">Tipo del resultado del comando.</typeparam>
    /// <param name="command">Comando concreto.</param>
    /// <param name="cancellationToken">Señal de cancelación.</param>
    /// <returns>Resultado del comando.</returns>
    public Task<Result<TResult>> SendAsync<TResult>(
        ICommand<TResult> command,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        var wrapper = (CommandResultWrapper<TResult>)CommandResultWrappers.GetOrAdd(
            command.GetType(),
            static commandType => Activator.CreateInstance(
                typeof(CommandResultWrapperImpl<,>).MakeGenericType(commandType, typeof(TResult)))!);
        return wrapper.HandleAsync(serviceProvider, command, cancellationToken);
    }

    private abstract class QueryWrapper<TResult>
    {

        /// <summary>
        /// Ejecuta el handler tipado de la consulta.
        /// </summary>
        /// <param name="serviceProvider">Contenedor del ámbito actual.</param>
        /// <param name="query">Instancia de la consulta.</param>
        /// <param name="cancellationToken">Señal de cancelación.</param>
        /// <returns>Resultado de la consulta.</returns>
        public abstract Task<Result<TResult>> HandleAsync(
            IServiceProvider serviceProvider,
            object query,
            CancellationToken cancellationToken);
    }

    private sealed class QueryWrapperImpl<TQuery, TResult> : QueryWrapper<TResult>
        where TQuery : IQuery<TResult>
    {

        /// <summary>
        /// Resuelve el handler de la consulta y delega su ejecución.
        /// </summary>
        /// <param name="serviceProvider">Contenedor del ámbito actual.</param>
        /// <param name="query">Instancia de la consulta.</param>
        /// <param name="cancellationToken">Señal de cancelación.</param>
        /// <returns>Resultado de la consulta.</returns>
        public override Task<Result<TResult>> HandleAsync(
            IServiceProvider serviceProvider,
            object query,
            CancellationToken cancellationToken) =>
            serviceProvider.GetRequiredService<IQueryHandler<TQuery, TResult>>()
                .HandleAsync((TQuery)query, cancellationToken);
    }

    private abstract class CommandWrapper
    {

        /// <summary>
        /// Ejecuta el handler tipado del comando sin resultado.
        /// </summary>
        /// <param name="serviceProvider">Contenedor del ámbito actual.</param>
        /// <param name="command">Instancia del comando.</param>
        /// <param name="cancellationToken">Señal de cancelación.</param>
        /// <returns>Resultado del comando.</returns>
        public abstract Task<Result> HandleAsync(
            IServiceProvider serviceProvider,
            object command,
            CancellationToken cancellationToken);
    }

    private sealed class CommandWrapperImpl<TCommand> : CommandWrapper
        where TCommand : ICommand
    {

        /// <summary>
        /// Resuelve el handler del comando y delega su ejecución.
        /// </summary>
        /// <param name="serviceProvider">Contenedor del ámbito actual.</param>
        /// <param name="command">Instancia del comando.</param>
        /// <param name="cancellationToken">Señal de cancelación.</param>
        /// <returns>Resultado del comando.</returns>
        public override Task<Result> HandleAsync(
            IServiceProvider serviceProvider,
            object command,
            CancellationToken cancellationToken) =>
            serviceProvider.GetRequiredService<ICommandHandler<TCommand>>()
                .HandleAsync((TCommand)command, cancellationToken);
    }

    private abstract class CommandResultWrapper<TResult>
    {

        /// <summary>
        /// Ejecuta el handler tipado del comando con resultado.
        /// </summary>
        /// <param name="serviceProvider">Contenedor del ámbito actual.</param>
        /// <param name="command">Instancia del comando.</param>
        /// <param name="cancellationToken">Señal de cancelación.</param>
        /// <returns>Resultado del comando.</returns>
        public abstract Task<Result<TResult>> HandleAsync(
            IServiceProvider serviceProvider,
            object command,
            CancellationToken cancellationToken);
    }

    private sealed class CommandResultWrapperImpl<TCommand, TResult> : CommandResultWrapper<TResult>
        where TCommand : ICommand<TResult>
    {

        /// <summary>
        /// Resuelve el handler del comando con resultado y delega su ejecución.
        /// </summary>
        /// <param name="serviceProvider">Contenedor del ámbito actual.</param>
        /// <param name="command">Instancia del comando.</param>
        /// <param name="cancellationToken">Señal de cancelación.</param>
        /// <returns>Resultado del comando.</returns>
        public override Task<Result<TResult>> HandleAsync(
            IServiceProvider serviceProvider,
            object command,
            CancellationToken cancellationToken) =>
            serviceProvider.GetRequiredService<ICommandHandler<TCommand, TResult>>()
                .HandleAsync((TCommand)command, cancellationToken);
    }
}
