using System.Globalization;

namespace MathNote.Math;

/// <summary>Small, offline, deterministic real-valued expression interpreter. Never evaluates C# or scripts.</summary>
public static class ExpressionEvaluator
{
    public static Func<double, double> Compile(string expression)
    {
        if (string.IsNullOrWhiteSpace(expression) || expression.Length > 256)
            throw new FormatException("Expression must contain 1–256 characters.");
        var parser = new Parser(expression);
        var root = parser.Parse();
        return x => root.Evaluate(x);
    }

    private interface INode { double Evaluate(double x); }
    private sealed record Constant(double Value) : INode { public double Evaluate(double x) => Value; }
    private sealed record Variable : INode { public double Evaluate(double x) => x; }
    private sealed record Negate(INode Inner) : INode { public double Evaluate(double x) => -Inner.Evaluate(x); }
    private sealed record Binary(char Op, INode Left, INode Right) : INode
    {
        public double Evaluate(double x)
        {
            double a = Left.Evaluate(x), b = Right.Evaluate(x);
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
    private sealed record Function(string Name, INode Argument) : INode
    {
        public double Evaluate(double x)
        {
            double v = Argument.Evaluate(x);
            return Name switch
            {
                "sin" => System.Math.Sin(v),
                "cos" => System.Math.Cos(v),
                "tan" => System.Math.Tan(v),
                "sqrt" => System.Math.Sqrt(v),
                "abs" => System.Math.Abs(v),
                "ln" => System.Math.Log(v),
                "log" => System.Math.Log10(v),
                "exp" => System.Math.Exp(v),
                "floor" => System.Math.Floor(v),
                "ceil" => System.Math.Ceiling(v),
                _ => double.NaN
            };
        }
    }

    private sealed class Parser(string text)
    {
        private int _index;
        private char Current => _index < text.Length ? text[_index] : '\0';
        private void SkipWhitespace()
        {
            while (char.IsWhiteSpace(Current)) _index++;
        }

        private bool Take(char symbol)
        {
            SkipWhitespace();
            if (Current != symbol) return false;
            _index++;
            return true;
        }

        public INode Parse()
        {
            var node = Addition();
            SkipWhitespace();
            if (Current != '\0') throw Error("Unexpected character");
            return node;
        }

        private INode Addition()
        {
            var node = Multiplication();
            while (true)
            {
                if (Take('+')) node = new Binary('+', node, Multiplication());
                else if (Take('-')) node = new Binary('-', node, Multiplication());
                else return node;
            }
        }

        private INode Multiplication()
        {
            var node = Unary();
            while (true)
            {
                if (Take('*')) node = new Binary('*', node, Unary());
                else if (Take('/')) node = new Binary('/', node, Unary());
                else return node;
            }
        }

        private INode Unary()
        {
            if (Take('+')) return Unary();
            if (Take('-')) return new Negate(Unary());
            return Power();
        }

        private INode Power()
        {
            var left = Primary();
            return Take('^') ? new Binary('^', left, Unary()) : left;
        }

        private INode Primary()
        {
            SkipWhitespace();
            if (Take('('))
            {
                var inside = Addition();
                if (!Take(')')) throw Error("Missing closing parenthesis");
                return inside;
            }

            if (char.IsDigit(Current) || Current == '.')
            {
                int start = _index;
                while (char.IsDigit(Current) || Current == '.') _index++;
                if (Current == 'e' || Current == 'E')
                {
                    _index++;
                    if (Current is '+' or '-') _index++;
                    while (char.IsDigit(Current)) _index++;
                }
                if (!double.TryParse(text[start.._index], NumberStyles.Float,
                        CultureInfo.InvariantCulture, out double value))
                    throw Error("Invalid number");
                return new Constant(value);
            }

            if (char.IsLetter(Current))
            {
                int start = _index;
                while (char.IsLetter(Current)) _index++;
                string identifier = text[start.._index].ToLowerInvariant();
                if (identifier == "x") return new Variable();
                if (identifier == "pi") return new Constant(System.Math.PI);
                if (identifier == "e") return new Constant(System.Math.E);
                if (!new[] { "sin", "cos", "tan", "sqrt", "abs", "ln", "log", "exp", "floor", "ceil" }
                        .Contains(identifier))
                    throw Error($"Unknown function or identifier '{identifier}'");
                if (!Take('(')) throw Error($"Expected '(' after {identifier}");
                var arg = Addition();
                if (!Take(')')) throw Error("Missing closing parenthesis");
                return new Function(identifier, arg);
            }
            throw Error("Expected number, x, function or '('");
        }

        private FormatException Error(string message) => new($"{message} at position {_index + 1}.");
    }
}
