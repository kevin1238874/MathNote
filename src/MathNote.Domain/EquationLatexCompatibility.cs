using System.Text.RegularExpressions;

namespace MathNote.Domain;

/// <summary>
/// Converts common LaTeX matrix environments into the matrix primitives
/// supported by the bundled WPF-Math renderer while preserving authored text.
/// </summary>
public static partial class EquationLatexCompatibility
{
    private const int MaximumEnvironmentDepth = 64;

    public static string ForRenderer(string latex)
    {
        if (string.IsNullOrWhiteSpace(latex)) return latex;
        string result = latex;
        for (int pass = 0; pass < MaximumEnvironmentDepth; pass++)
        {
            bool replaced = false;
            foreach (Match end in MatrixEnvironmentEnd().Matches(result))
            {
                string environment = end.Groups["environment"].Value;
                string beginToken = $@"\begin{{{environment}}}";
                int begin = result.LastIndexOf(beginToken, end.Index, StringComparison.Ordinal);
                if (begin < 0) continue;
                int bodyStart = begin + beginToken.Length;
                string body = result[bodyStart..end.Index];
                string replacement = WrapMatrix(environment, body);
                result = string.Concat(result.AsSpan(0, begin), replacement,
                    result.AsSpan(end.Index + end.Length));
                replaced = true;
                break;
            }
            if (!replaced) return result;
        }
        throw new FormatException("The equation contains too many nested matrix environments.");
    }

    private static string WrapMatrix(string environment, string body) => environment switch
    {
        "matrix" or "smallmatrix" => $@"\matrix{{{body}}}",
        // XAML-Math's \pmatrix primitive renders square brackets rather than
        // LaTeX's round parentheses. Build the delimiters around one matrix atom
        // so the rows share a baseline and the result keeps pmatrix semantics.
        "pmatrix" => $@"\left(\matrix{{{body}}}\right)",
        "bmatrix" => $@"\left[\matrix{{{body}}}\right]",
        "Bmatrix" => $@"\left\{{\matrix{{{body}}}\right\}}",
        "vmatrix" => $@"\left|\matrix{{{body}}}\right|",
        "Vmatrix" => $@"\left\|\matrix{{{body}}}\right\|",
        _ => body
    };

    [GeneratedRegex(@"\\end\{(?<environment>matrix|smallmatrix|pmatrix|bmatrix|Bmatrix|vmatrix|Vmatrix)\}")]
    private static partial Regex MatrixEnvironmentEnd();
}
