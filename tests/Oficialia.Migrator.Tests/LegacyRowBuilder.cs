using Oficialia.Migrator.Cleaning;
using Oficialia.Migrator.Legacy;

namespace Oficialia.Migrator.Tests;

// Builder pattern: creates a valid, SYNTHETIC legacy row (no real person) and lets
// each test change only the fields it cares about:
//   var row = new LegacyRowBuilder().Folio("0011-2026O").Turno("13").Build();
public sealed class LegacyRowBuilder
{
    private int _rowNumber = 1;
    private string _folio = "0001-2026O";
    private string _turno = "1";
    private string _paterno = "PRUEBA";
    private string _materno = "FICTICIO";
    private string _nombre = "PERSONA";
    private string _cargo = "Director";
    private string _uaEnvia = "Dependencia de Prueba";
    private string _telefono = "7710000000";
    private string _fechaRecibido = "2026-02-06 00:00:00";
    private string _fechaTurnado = "2026-02-06 10:30:00";
    private string _resumen = "Asunto de prueba";
    private string _sector = "18";
    private string _municipio = "47";
    private string _remitidoA = "Unidad de Asuntos Jurídicos";
    private string _areaRemitido = "*";
    private string _anexos = "S/A";
    private string _hipervinculo = @"\\server\oficios\0001.pdf#\\server\oficios\0001.pdf#";

    public LegacyRowBuilder RowNumber(int value) { _rowNumber = value; return this; }
    public LegacyRowBuilder Folio(string value) { _folio = value; return this; }
    public LegacyRowBuilder Turno(string value) { _turno = value; return this; }
    public LegacyRowBuilder Sender(string paterno, string materno, string nombre, string cargo) =>
        Set(() => { _paterno = paterno; _materno = materno; _nombre = nombre; _cargo = cargo; });
    public LegacyRowBuilder UaEnvia(string value) { _uaEnvia = value; return this; }
    public LegacyRowBuilder Telefono(string value) { _telefono = value; return this; }
    public LegacyRowBuilder FechaRecibido(string value) { _fechaRecibido = value; return this; }
    public LegacyRowBuilder FechaTurnado(string value) { _fechaTurnado = value; return this; }
    public LegacyRowBuilder Sector(string value) { _sector = value; return this; }
    public LegacyRowBuilder Municipio(string value) { _municipio = value; return this; }
    public LegacyRowBuilder RemitidoA(string value) { _remitidoA = value; return this; }
    public LegacyRowBuilder AreaRemitido(string value) { _areaRemitido = value; return this; }
    public LegacyRowBuilder Anexos(string value) { _anexos = value; return this; }
    public LegacyRowBuilder Hipervinculo(string value) { _hipervinculo = value; return this; }

    public LegacyRow Build() => new()
    {
        RowNumber = _rowNumber,
        Folio = _folio,
        Turno = _turno,
        Paterno = _paterno,
        Materno = _materno,
        Nombre = _nombre,
        CargoEnvia = _cargo,
        UaEnvia = _uaEnvia,
        Telefono = _telefono,
        FechaRecibido = _fechaRecibido,
        FechaTurnado = _fechaTurnado,
        ResumenAsunto = _resumen,
        Sector = _sector,
        Municipio = _municipio,
        RemitidoA = _remitidoA,
        AreaRemitido = _areaRemitido,
        Anexos = _anexos,
        Hipervinculo = _hipervinculo,
    };

    // Runs one rule on the built row and returns the context, to inspect Draft/Issues.
    public RowContext Run(params ICleaningRule[] rules)
    {
        var context = new RowContext(Build());
        foreach (var rule in rules)
        {
            rule.Apply(context);
        }

        return context;
    }

    private LegacyRowBuilder Set(Action change)
    {
        change();
        return this;
    }
}
