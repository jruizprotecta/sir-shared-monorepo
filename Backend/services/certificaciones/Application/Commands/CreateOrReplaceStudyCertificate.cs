using SIR.Application.Common.Messaging;
using SIR.Certificaciones.Application.Ports;
using SIR.Certificaciones.Domain;
using SIR.SharedKernel.Results;

namespace SIR.Certificaciones.Application.Commands;

public sealed record CreateOrReplaceStudyCertificateCommand(
    string PolicyNumber,
    int BeneficiaryOrder,
    DateOnly StartDate,
    DateOnly EndDate,
    int EndorsementNumber,
    string InstitutionName,
    DateOnly ReceptionDate,
    DateOnly EffectiveDate,
    bool DniCheck,
    bool DjuCheck,
    bool PesCheck,
    bool BnoCheck,
    bool IsActive,
    DateOnly MaxContinuityDate,
    string? AuditUser) : ICommand<StudyCertificate>;

internal sealed class CreateOrReplaceStudyCertificateHandler(IStudyCertificateRepository repository)
    : ICommandHandler<CreateOrReplaceStudyCertificateCommand, StudyCertificate>
{

    /// <summary>
    /// Valida las reglas de dominio del certificado y delega su guardado transaccional con relectura.
    /// </summary>
    /// <param name="command">Datos del certificado y usuario técnico de auditoría.</param>
    /// <param name="cancellationToken">Señal de cancelación de la operación.</param>
    /// <returns>Certificado persistido o error de validación/negocio.</returns>
    public async Task<Result<StudyCertificate>> HandleAsync(
        CreateOrReplaceStudyCertificateCommand command,
        CancellationToken cancellationToken)
    {
        var draft = StudyCertificateDraft.Create(
            command.PolicyNumber,
            command.BeneficiaryOrder,
            command.StartDate,
            command.EndDate,
            command.EndorsementNumber,
            command.InstitutionName,
            command.ReceptionDate,
            command.EffectiveDate,
            command.DniCheck,
            command.DjuCheck,
            command.PesCheck,
            command.BnoCheck,
            command.IsActive,
            command.MaxContinuityDate,
            command.AuditUser);

        if (draft.IsFailure) return draft.Error;

        return await repository.UpsertAsync(draft.Value, cancellationToken);
    }
}
