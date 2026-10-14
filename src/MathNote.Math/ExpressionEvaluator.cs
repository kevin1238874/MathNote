using System.Globalization;

namespace MathNote.Math;

/// <summary>
/// Offline, deterministic real-valued expression interpreter. It evaluates a small
/// mathematical grammar only; it never compiles C#, invokes scripts, or performs I/O.
/// </summary>
public static class ExpressionEvaluator
{
    public static Func<double, double> Compile(string expression)
    {
        RealExpression compiled = CompileExpression(expression);
        return x => compiled.Evaluate(x);
    }

    public static RealExpression CompileExpression(string expression)
    {
        string normalized = Normalize(expression);
        if (normalized.Length is < 1 or > 512)
            throw new FormatException("Expression must contain 1–512 characters.");
        var parser = new Parser(normalized);
        INode root = parser.Parse();
        return new RealExpression(root, parser.Variables);
    }

    private static string Normalize(string expression)
    {
        if (string.IsNullOrWhiteSpace(expression)) return string.Empty;
        string result = expression.Trim()
            .Replace('−', '-').Replace('×', '*').Replace('÷', '/').Replace("π", "pi");
        int equals = result.IndexOf('=');
        if (equals >= 0)
        {
            string left = result[..equals].Trim();
            if (left.Equals("y", StringComparison.OrdinalIgnoreCase) ||
                left.StartsWith("f(", StringComparison.OrdinalIgnoreCase))
                result = result[(equals + 1)..].Trim();
        }
        return result;
    }

    internal interface INode { double Evaluate(IReadOnlyDictionary<string, double> variables); }

    internal enum FeatureKind { DomainBoundary, NonDifferentiable }

    internal sealed record FeatureProbe(FeatureKind Kind, Func<double, double> Evaluate);

    internal static IReadOnlyList<FeatureProbe> CreateFeatureProbes(RealExpression expression,
        IReadOnlyDictionary<string, double>? parameters = null)
    {
        var probes = new List<FeatureProbe>();
        double EvaluateNode(INode node, double x)
        {
            var values = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase) { ["x"] = x };
            if (parameters is not null)
                foreach (var pair in parameters) values[pair.Key] = pair.Value;
            return node.Evaluate(values);
        }

        void Add(FeatureKind kind, Func<double, double> evaluate) =>
            probes.Add(new FeatureProbe(kind, evaluate));

        void Visit(INode node)
        {
            switch (node)
            {
                case Negate negate:
                    Visit(negate.Inner);
                    break;
                case Binary binary:
                    Visit(binary.Left);
                    Visit(binary.Right);
                    if (binary.Op == '/')
                        Add(FeatureKind.DomainBoundary, x => EvaluateNode(binary.Right, x));
                    break;
                case Function function:
                    foreach (INode argument in function.Arguments) Visit(argument);
                    switch (function.Name)
                    {
                        case "sqrt":
                        case "ln":
                        case "log":
                            Add(FeatureKind.DomainBoundary, x => EvaluateNode(function.Arguments[0], x));
                            break;
                        case "tan":
                            Add(FeatureKind.DomainBoundary,
                                x => System.Math.Cos(EvaluateNode(function.Arguments[0], x)));
                            break;
                        case "asin":
                        case "acos":
                            Add(FeatureKind.DomainBoundary,
                                x => EvaluateNode(function.Arguments[0], x) - 1);
                            Add(FeatureKind.DomainBoundary,
                                x => EvaluateNode(function.Arguments[0], x) + 1);
                            break;
                        case "abs":
                            Add(FeatureKind.NonDifferentiable,
                                x => EvaluateNode(function.Arguments[0], x));
                            break;
                    }
                    break;
            }
        }

        Visit(expression.Root);
        return probes;
    }
    private sealed record Constant(double Value) : INode
    {
        public double Evaluate(IReadOnlyDictionary<string, double> variables) => Value;
    }
    private sealed record Variable(string Name) : INode
    {
        public double Evaluate(IReadOnlyDictionary<string, double> variables) =>
            variables.TryGetValue(Name, out double value) ? value : 0;
    }
    private sealed record Negate(INode Inner) : INode
    {
        public double Evaluate(IReadOnlyDictionary<string, double> variables) => -Inner.Evaluate(variables);
    }
    private sealed record Binary(char Op, INode Left, INode Right) : INode
    {
        public double Evaluate(IReadOnlyDictionary<string, double> variables)
        {
            double a = Left.Evaluate(variables), b = Right.Evaluate(variables);
            return Op switch
            {
                '+' => a + b,
                '-' => a - b,
                '*' => a * b,
                '/' => a / b,
                '^' => System.Math.Pow(a, b),
                _ => double.NaN
            };
        }
    }
    private sealed record Function(string Name, IReadOnlyList<INode> Arguments) : INode
    {
        public double Evaluate(IReadOnlyDictionary<string, double> variables)
        {
            double a = Arguments[0].Evaluate(variables);
            return Name switch
            {
                "sin" => System.Math.Sin(a),
                "cos" => System.Math.Cos(a),
                "tan" => System.Math.Tan(a),
                "asin" => System.Math.Asin(a),
                "acos" => System.Math.Acos(a),
                "atan" => System.Math.Atan(a),
                "sqrt" => System.Math.Sqrt(a),
                "abs" => System.Math.Abs(a),
                "ln" => System.Math.Log(a),
                "log" => System.Math.Log10(a),
                "exp" => System.Math.Exp(a),
                "floor" => System.Math.Floor(a),
                "ceil" => System.Math.Ceiling(a),
                "round" => System.Math.Round(a),
                "sign" => System.Math.Sign(a),
                "min" => System.Math.Min(a, Arguments[1].Evaluate(variables)),
                "max" => System.Math.Max(a, Arguments[1].Evaluate(variables)),
                "pow" => System.Math.Pow(a, Arguments[1].Evaluate(variables)),
                _ => double.NaN
            };
        }
    }

    private sealed class Parser(string text)
    {
        private static readonly HashSet<string> OneArgumentFunctions = new(StringComparer.OrdinalIgnoreCase)
        {
            "sin", "cos", "tan", "asin", "acos", "atan", "sqrt", "abs", "ln", "log",
            "exp", "floor", "ceil", "round", "sign"
        };
        private static readonly HashSet<string> TwoArgumentFunctions = new(StringComparer.OrdinalIgnoreCase)
            { "min", "max", "pow" };
        private int _index;
        public HashSet<string> Variables { get; } = new(StringComparer.OrdinalIgnoreCase);
        private char Current => _index < text.Length ? text[_index] : '\0';

        private void SkipWhitespace() { while (char.IsWhiteSpace(Current)) _index++; }

        private bool Take(char symbol)
        {
            SkipWhitespace();
            if (Current != symbol) return false;
            _index++;
            return true;
        }

        public INode Parse()
        {
            INode node = Addition();
            SkipWhitespace();
            if (Current != '\0') throw Error("Unexpected character");
            return node;
        }

        private INode Addition()
        {
            INode node = Multiplication();
            while (true)
            {
                if (Take('+')) node = new Binary('+', node, Multiplication());
                else if (Take('-')) node = new Binary('-', node, Multiplication());
                else return node;
            }
        }

        private INode Multiplication()
        {
            INode node = Unary();
            while (true)
            {
                if (Take('*')) node = new Binary('*', node, Unary());
                else if (Take('/')) node = new Binary('/', node, Unary());
                else if (StartsPrimary()) node = new Binary('*', node, Unary());
                else return node;
            }
        }

        private bool StartsPrimary()
        {
            SkipWhitespace();
            return Current == '(' || Current == '.' || char.IsDigit(Current) || char.IsLetter(Current) || Current == '_';
        }

        private INode Unary()
        {
            if (Take('+')) return Unary();
            if (Take('-')) return new Negate(Unary());
            return Power();
        }

        private INode Power()
        {
            INode left = Primary();
            return Take('^') ? new Binary('^', left, Unary()) : left;
        }

        private INode Primary()
        {
            SkipWhitespace();
            if (Take('('))
            {
                INode inside = Addition();
                if (!Take(')')) throw Error("Missing closing parenthesis");
                return inside;
            }

            if (char.IsDigit(Current) || Current == '.')
            {
                int start = _index;
                bool dot = false;
                while (char.IsDigit(Current) || (!dot && Current == '.'))
                {
                    if (Current == '.') dot = true;
                    _index++;
                }
                if (Current is 'e' or 'E')
                {
                    _index++;
                    if (Current is '+' or '-') _index++;
                    int exponentStart = _index;
                    while (char.IsDigit(Current)) _index++;
                    if (exponentStart == _index) throw Error("Invalid exponent");
                }
                if (!double.TryParse(text[start.._index], NumberStyles.Float,
                        CultureInfo.InvariantCulture, out double value))
                    throw Error("Invalid number");
                return new Constant(value);
            }

            if (char.IsLetter(Current) || Current == '_')
            {
                int start = _index;
                while (char.IsLetterOrDigit(Current) || Current == '_') _index++;
                string identifier = text[start.._index].ToLowerInvariant();
                if (identifier == "pi") return new Constant(System.Math.PI);
                if (identifier == "e") return new Constant(System.Math.E);
                if (!OneArgumentFunctions.Contains(identifier) && !TwoArgumentFunctions.Contains(identifier))
                {
                    SkipWhitespace();
                    if (Current == '(') throw Error($"Unknown function '{identifier}'");
                    Variables.Add(identifier);
                    return new Variable(identifier);
                }
                if (!Take('(')) throw Error($"Expected '(' after {identifier}");
                var arguments = new List<INode> { Addition() };
                if (Take(',')) arguments.Add(Addition());
                if (!Take(')')) throw Error("Missing closing parenthesis");
                int expected = TwoArgumentFunctions.Contains(identifier) ? 2 : 1;
                if (arguments.Count != expected)
                    throw Error($"{identifier} expects {expected} argument(s)");
                return new Function(identifier, arguments);
            }
            throw Error("Expected a number, variable, function, or '('");
        }

        private FormatException Error(string message) => new($"{message} at position {_index + 1}.");
    }
}

public sealed class RealExpression
{
    private readonly ExpressionEvaluator.INode _root;

    internal RealExpression(ExpressionEvaluator.INode root, IEnumerable<string> variables)
    {
        _root = root;
        Variables = variables.OrderBy(value => value, StringComparer.OrdinalIgnoreCase).ToArray();
    }

    internal ExpressionEvaluator.INode Root => _root;

    public IReadOnlyList<string> Variables { get; }

    public double Evaluate(double x, IReadOnlyDictionary<string, double>? parameters = null)
    {
        var values = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase) { ["x"] = x };
        if (parameters is not null)
            foreach (var pair in parameters) values[pair.Key] = pair.Value;
        return _root.Evaluate(values);
    }

    public double Evaluate(IReadOnlyDictionary<string, double> variables) =>
        _root.Evaluate(variables);
}
