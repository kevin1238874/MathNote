using AngouriMath;

namespace MathNote.Math;

public enum CasOperation
{
    Simplify, Expand, Factor, Solve, Differentiate, Integrate, Substitute, Evaluate
}

public sealed record CasResult(string Text, string Latex);

/// <summary>
/// Offline symbolic-math facade. Keeping AngouriMath behind this small boundary prevents
/// the notebook UI and persisted document format from depending on a third-party AST.
/// </summary>
public static class CasService
{
    public static CasResult Execute(CasOperation operation, string input,
        string variable = "x", string substitution = "0")
    {
        if (string.IsNullOrWhiteSpace(input)) throw new FormatException("Enter a CAS expression.");
        variable = NormalizeVariable(variable);
        try
        {
            Entity expression = input.Trim();
            Entity result = operation switch
            {
                CasOperation.Simplify => expression.Simplify(),
                CasOperation.Expand => expression.Expand(),
                CasOperation.Factor => expression.Factorize(),
                CasOperation.Solve => Solve(expression, input, variable),
                CasOperation.Differentiate => expression.Differentiate(variable).Simplify(),
                CasOperation.Integrate => expression.Integrate(variable).InnerSimplified,
                CasOperation.Substitute => expression.Substitute(variable, Parse(substitution)).Simplify(),
                CasOperation.Evaluate => expression.EvalNumerical(),
                _ => throw new ArgumentOutOfRangeException(nameof(operation))
            };
            return Result(result);
        }
        catch (Exception exception) when (exception is not OutOfMemoryException and not StackOverflowException)
        {
            throw new FormatException($"CAS could not process the expression: {exception.Message}", exception);
        }
    }

    public static CasResult SolveSystem(IEnumerable<string> equations, IEnumerable<string> variables)
    {
        string[] equationList = equations.Select(value => value.Trim()).Where(value => value.Length > 0).ToArray();
        string[] variableList = variables.Select(NormalizeVariable).Distinct(StringComparer.Ordinal).ToArray();
        if (equationList.Length < 2) throw new FormatException("Enter at least two equations, separated by semicolons.");
        if (variableList.Length == 0) throw new FormatException("Enter the variables to solve.");
        try
        {
            Entity[] equationEntities = equationList.Select(ParseEquationAsZero).ToArray();
            Entity.Variable[] variableEntities = variableList.Select(MathS.Var).ToArray();
            var solved = MathS.Equations(equationEntities).Solve(variableEntities)
                ?? throw new FormatException("The system could not be solved symbolically.");
            var result = solved.Simplify();
            return Result(result);
        }
        catch (Exception exception) when (exception is not OutOfMemoryException and not StackOverflowException)
        {
            throw new FormatException($"CAS could not solve the system: {exception.Message}", exception);
        }
    }

    public static CasResult Matrix(string input, string operation)
    {
        try
        {
            Entity expression = input.Trim();
            if (expression is not Entity.Matrix matrix)
                throw new FormatException("Use matrix syntax such as [[1,2],[3,4]].");
            Entity? result = operation.ToLowerInvariant() switch
            {
                "determinant" => matrix.Determinant,
                "inverse" => matrix.Inverse,
                "transpose" => matrix.T,
                "trace" => matrix.Trace,
                _ => throw new FormatException("Unknown matrix operation.")
            };
            if (result is null) throw new FormatException("The matrix operation is undefined.");
            return Result(result.Simplify());
        }
        catch (FormatException) { throw; }
        catch (Exception exception) when (exception is not OutOfMemoryException and not StackOverflowException)
        {
            throw new FormatException($"CAS could not process the matrix: {exception.Message}", exception);
        }
    }

    public static CasResult Vector(string left, string right, string operation)
    {
        try
        {
            Entity[] a = ParseVector(left);
            Entity[] b = string.IsNullOrWhiteSpace(right) ? [] : ParseVector(right);
            Entity[] result;
            switch (operation.ToLowerInvariant())
            {
                case "add":
                case "subtract":
                    if (a.Length != b.Length) throw new FormatException("Vectors must have the same dimension.");
                    result = a.Zip(b, (x, y) => operation.Equals("add", StringComparison.OrdinalIgnoreCase) ? x + y : x - y)
                        .Select(value => value.Simplify()).ToArray();
                    return VectorResult(result);
                case "dot":
                    if (a.Length != b.Length) throw new FormatException("Vectors must have the same dimension.");
                    return Result(a.Zip(b, (x, y) => x * y).Aggregate((x, y) => x + y).Simplify());
                case "cross":
                    if (a.Length != 3 || b.Length != 3) throw new FormatException("Cross product requires two 3D vectors.");
                    result =
                    [
                        (a[1] * b[2] - a[2] * b[1]).Simplify(),
                        (a[2] * b[0] - a[0] * b[2]).Simplify(),
                        (a[0] * b[1] - a[1] * b[0]).Simplify()
                    ];
                    return VectorResult(result);
                case "magnitude":
                    Entity squared = a.Select(value => value * value).Aggregate((x, y) => x + y);
                    Entity magnitude = $"sqrt({squared})";
                    return Result(magnitude.Simplify());
                default: throw new FormatException("Unknown vector operation.");
            }
        }
        catch (FormatException) { throw; }
        catch (Exception exception) when (exception is not OutOfMemoryException and not StackOverflowException)
        { throw new FormatException($"CAS could not process the vector: {exception.Message}", exception); }
    }

    private static Entity[] ParseVector(string input)
    {
        string text = input.Trim().Trim('[', ']', '(', ')');
        Entity[] values = text.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(Parse).ToArray();
        if (values.Length == 0) throw new FormatException("Use vector syntax such as 1, 2, 3.");
        return values;
    }

    private static CasResult VectorResult(IReadOnlyList<Entity> values) => new(
        $"[{string.Join(", ", values)}]",
        $"\\left({string.Join(", ", values.Select(value => value.Latexize()))}\\right)");

    private static Entity Parse(string value)
    {
        if (string.IsNullOrWhiteSpace(value)) throw new FormatException("Enter a substitution value.");
        Entity entity = value.Trim();
        return entity;
    }

    private static Entity ParseEquationAsZero(string value)
    {
        int equals = value.IndexOf('=');
        if (equals < 0) return Parse(value);
        if (equals == 0 || equals == value.Length - 1 || value.IndexOf('=', equals + 1) >= 0)
            throw new FormatException($"Invalid equation '{value}'.");
        return Parse($"({value[..equals]})-({value[(equals + 1)..]})");
    }

    private static Entity Solve(Entity expression, string raw, string variable)
    {
        if (raw.Contains('=') || raw.Contains('<') || raw.Contains('>'))
            return expression.Solve(variable);
        return expression.SolveEquation(variable);
    }

    private static string NormalizeVariable(string value)
    {
        value = value.Trim();
        if (value.Length == 0 || !char.IsLetter(value[0]) || value.Any(character => !char.IsLetterOrDigit(character) && character != '_'))
            throw new FormatException("A variable must start with a letter and contain only letters, digits, or underscore.");
        return value;
    }

    private static CasResult Result(Entity entity) => new(entity.ToString(), entity.Latexize());
}
