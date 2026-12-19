using System.Globalization;
using System.Text;

namespace Modomium.Features.PerfBench
{
    /// <summary>
    /// CSV table in long format (one value per line: <c>section,element,measure,value,unit</c>), invariant culture,
    /// fields quoted only when they contain a comma, a quote or a line break. Non-finite numbers (measurement
    /// impossible) written empty. Pure logic, tested.
    /// </summary>
    internal sealed class CsvTable
    {
        public const string Header = "section,element,measure,value,unit";

        private readonly StringBuilder m_text = new StringBuilder(Header + "\n");

        public int Rows { get; private set; }

        public void Add(string section, string element, string measure, double value, string unit)
            => Add(section, element, measure, Number(value), unit);

        public void Add(string section, string element, string measure, string value, string unit)
        {
            m_text.Append(Field(section)).Append(',').Append(Field(element)).Append(',').Append(Field(measure))
                .Append(',').Append(Field(value)).Append(',').Append(Field(unit)).Append('\n');
            Rows++;
        }

        public override string ToString() => m_text.ToString();

        public static string Number(double value)
            => double.IsNaN(value) || double.IsInfinity(value) ? "" : value.ToString("0.####", CultureInfo.InvariantCulture);

        public static string Field(string text)
        {
            text ??= "";
            if (text.IndexOfAny(new[] { ',', '"', '\n', '\r' }) < 0) return text;
            return "\"" + text.Replace("\"", "\"\"") + "\"";
        }
    }
}
