namespace ProyectoExcel.Services.Empresas
{
    /// <summary>
    /// Lista maestra de empresas/clientes válidos.
    /// Se usa en la validación CMT-005 para verificar que Comments/Notes
    /// contiene al menos una empresa reconocida.
    /// Búsqueda por subcadena case-insensitive: "Acciona" detecta
    /// "Acciona - APM", "OCP Acciona", etc.
    /// Se pueden retirar o añadir según convenga.
    /// </summary>
    public static class Lista_empresas
    {
        private static readonly List<string> _empresas =
        [
            "Acciona",
            "AGBAR",
            "Afflelou",
            "Almirall",
            "ALLFUNDS",
            "Andbank",
            "Aviva",
            "BBVA",
            "Banca March",
            "Banco Sabadell",
            "Banco Santander",
            "Bankinter",
            "Cajamar",
            "Carrefour",
            "CaixaBank",
            "Cellnex",
            "Cepsa",
            "CIRSA",
            "Codere",
            "DKV",
            "EDP",
            "EJIE",
            "EULEN",
            "Esteve",
            "EXPAL",
            "FCC",
            "Ferrovial",
            "FINSA",
            "Gestamp",
            "GMV",
            "Gobierno de Aragón",
            "Ibercaja",
            "Iberdrola",
            "IFEMA",
            "IMI",
            "Inditex",
            "INE",
            "Junta de Castilla la Mancha",
            "Junta de Castilla y León",
            "LaLiga",
            "Logirail",
            "Logista",
            "Lusiadas",
            "Mango",
            "Mapfre",
            "MAXAM",
            "MAZARS",
            "MC Mutual",
            "Mercadona",
            "MRW",
            "Novo Banco",
            "ONCE",
            "Orange",
            "Pikolin",
            "Pladur",
            "Prima",
            "Puig",
            "Redexis",
            "Renfe",
            "SAS",
            "Sacyl",
            "SegurCaixa",
            "Serveo",
            "SEUR",
            "Teka",
            "Telefónica",
            "UNICAJA",
            "UNIR",
            "VidaCaixa",
            "Xunta",
            "Zurich"
        ];

        /// <summary>
        /// Comprueba si el texto contiene al menos una empresa/proyecto de la lista maestra.
        /// Búsqueda case-insensitive por subcadena.
        /// </summary>
        public static bool ContieneEmpresa(string texto)
        {
            if (string.IsNullOrWhiteSpace(texto)) return false;
            return _empresas.Any(e => texto.Contains(e, StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>
        /// Devuelve el nombre de la primera empresa encontrada en el texto,
        /// o null si no coincide ninguna. Case-insensitive por subcadena.
        /// </summary>
        public static string? ObtenerEmpresaEncontrada(string texto)
        {
            if (string.IsNullOrWhiteSpace(texto)) return null;
            return _empresas.FirstOrDefault(e => texto.Contains(e, StringComparison.OrdinalIgnoreCase));
        }
    }
}
