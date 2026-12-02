using SIR.Certificaciones.Infrastructure.Adapters.Oracle.Inputs;
using SIR.Data.Oracle;

namespace SIR.Certificaciones.Infrastructure.Adapters.Oracle;

public static class StudyCertificateOracleCalls
{

    /// <summary>
    /// Prepara el listado de certificados de estudios de un beneficiario.
    /// </summary>
    /// <param name="calls">Factory asociado al ejecutor o sesión activa.</param>
    /// <param name="input">Póliza normalizada y orden del beneficiario.</param>
    /// <param name="messageSize">Tamaño máximo del mensaje técnico de salida.</param>
    /// <returns>Llamada fluida configurada.</returns>
    public static OracleCall ListStudyCertificates(
        OracleCallFactory calls,
        ListStudyCertificatesInput input,
        int messageSize = 4000) =>
        calls.Procedure(OraclePackage.StudyCertificates, "sp_lst_cert_estudio")
            .InVarchar2("p_ivnum_poliza", input.PolicyNumber)
            .InNumber("p_innum_orden", input.BeneficiaryOrder)
            .OutCursor("p_occursor")
            .StandardStatus(messageSize: messageSize);

    /// <summary>
    /// Prepara la función que comprueba si existe un certificado de estudios.
    /// </summary>
    /// <param name="calls">Factory asociado al ejecutor o sesión activa.</param>
    /// <param name="input">Póliza, orden del beneficiario y fecha de inicio en formato YYYYMMDD.</param>
    /// <param name="messageSize">Tamaño máximo del mensaje técnico de salida.</param>
    /// <returns>Llamada con retorno VARCHAR2 (fecha de término) o NULL si no existe.</returns>
    public static OracleCall CheckStudyCertificateExistence(
        OracleCallFactory calls,
        CheckStudyCertificateExistenceInput input,
        int messageSize = 4000) =>
        calls.Function(OraclePackage.StudyCertificates, "fn_val_ben_existe_cert")
            .ReturnVarchar2(8)
            .InVarchar2("p_ivnum_poliza", input.PolicyNumber)
            .InNumber("p_innum_orden", input.BeneficiaryOrder)
            .InVarchar2("p_ivfec_inicer", input.StartDate)
            .StandardStatus(messageSize: messageSize);

    /// <summary>
    /// Prepara la consulta de antecedentes usados para elaborar el reporte de certificados.
    /// </summary>
    /// <param name="calls">Factory asociado al ejecutor o sesión activa.</param>
    /// <param name="input">Póliza normalizada y orden del beneficiario.</param>
    /// <param name="messageSize">Tamaño máximo del mensaje técnico de salida.</param>
    /// <returns>Llamada fluida configurada.</returns>
    public static OracleCall ListCertificateReports(
        OracleCallFactory calls,
        ListCertificateReportsInput input,
        int messageSize = 4000) =>
        calls.Procedure(OraclePackage.StudyCertificates, "sp_lst_antecedentes_cert")
            .InVarchar2("p_idnumpoliza", input.PolicyNumber)
            .InNumber("p_idnumorden", input.BeneficiaryOrder)
            .OutCursor("po_cursor")
            .StandardStatus(messageSize: messageSize);

    /// <summary>
    /// Prepara el registro o reemplazo de un certificado de estudios.
    /// </summary>
    /// <param name="calls">Factory asociado al ejecutor o sesión activa.</param>
    /// <param name="input">Valores normalizados del certificado y usuario técnico de auditoría.</param>
    /// <param name="messageSize">Tamaño máximo del mensaje técnico de salida.</param>
    /// <returns>Llamada fluida configurada.</returns>
    public static OracleCall CreateOrReplaceStudyCertificate(
        OracleCallFactory calls,
        CreateOrReplaceStudyCertificateInput input,
        int messageSize = 4000) =>
        calls.Procedure(OraclePackage.StudyCertificates, "sp_upsert_cert_estudio")
            .InVarchar2("p_ivnum_poliza", input.PolicyNumber)
            .InNumber("p_idnum_orden", input.BeneficiaryOrder)
            .InVarchar2("p_ivfec_inicer", input.StartDate)
            .InVarchar2("p_ivfec_tercer", input.EndDate)
            .InNumber("p_innum_endoso", input.EndorsementNumber)
            .InVarchar2("p_ivinstitucion", input.InstitutionName)
            .InVarchar2("p_ivfecrecep", input.ReceptionDate)
            .InVarchar2("p_ivfecefecto", input.EffectiveDate)
            .InVarchar2("p_ivusu_crea", input.AuditUser)
            .InNumber("p_iddni", input.DniCheck)
            .InNumber("p_iddju", input.DjuCheck)
            .InNumber("p_idpes", input.PesCheck)
            .InNumber("p_idbno", input.BnoCheck)
            .InNumber("p_inestactivo", input.IsActive)
            .InVarchar2("p_ivfec_maxcont", input.MaxContinuityDate)
            .StandardStatus(messageSize: messageSize);

    /// <summary>
    /// Prepara la consulta de beneficiarios adultos con estudios registrados.
    /// </summary>
    /// <param name="calls">Factory asociado al ejecutor o sesión activa.</param>
    /// <param name="input">Entrada vacía de la operación.</param>
    /// <param name="messageSize">Tamaño máximo del mensaje técnico de salida.</param>
    /// <returns>Llamada fluida configurada.</returns>
    public static OracleCall ListAdultStudentBeneficiaries(
        OracleCallFactory calls,
        ListAdultStudentBeneficiariesInput input,
        int messageSize = 4000)
    {
        _ = input;
        return calls.Procedure(OraclePackage.StudyCertificates, "sp_lst_beneficiarios_18_conest")
            .OutCursor("p_occursor")
            .StandardStatus(messageSize: messageSize);
    }
}
