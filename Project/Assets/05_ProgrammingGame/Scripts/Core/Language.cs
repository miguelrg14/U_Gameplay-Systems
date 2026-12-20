// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Gameplay.ProgrammingGame
{
    /// <summary> A mistake in the player's program, with the line it was found on </summary>
    public sealed class ScriptError : Exception
    {
        public readonly int Line;
        public ScriptError(string message, int line) : base(message) => Line = line;
        public override string ToString() => $"Line {Line}: {Message}";
    }

    public enum TokenKind
    {
        Number, String, Identifier,
        Def, If, Else, While, Return, And, Or, Not, True, False,
        LeftParen, RightParen, LeftBrace, RightBrace, Comma,
        Assign, Equal, NotEqual, Less, LessEqual, Greater, GreaterEqual,
        Plus, Minus, Star, Slash, Percent,
        End,
    }

    public readonly struct Token
    {
        public readonly TokenKind Kind;
        public readonly string Text;
        public readonly double Number;
        public readonly int Line;

        public Token(TokenKind kind, string text, int line, double number = 0)
        {
            Kind = kind;
            Text = text;
            Line = line;
            Number = number;
        }

        public override string ToString() => Kind == TokenKind.End ? "end of program" : $"'{Text}'";
    }

    /// <summary>
    ///     Turns source text into tokens. Newlines carry no meaning (statements need no separator) and # starts a
    ///     comment to the end of the line
    /// </summary>
    public static class Lexer
    {
        static readonly Dictionary<string, TokenKind> Keywords = new Dictionary<string, TokenKind>
        {
            ["def"] = TokenKind.Def, ["if"] = TokenKind.If, ["else"] = TokenKind.Else, ["while"] = TokenKind.While,
            ["return"] = TokenKind.Return, ["and"] = TokenKind.And, ["or"] = TokenKind.Or, ["not"] = TokenKind.Not,
            ["true"] = TokenKind.True, ["false"] = TokenKind.False,
        };

        public static List<Token> Tokenize(string source)
        {
            var tokens = new List<Token>();
            int i = 0, line = 1;
            while (i < source.Length)
            {
                char c = source[i];
                if (c == '\n')
                {
                    line++;
                    i++;
                    continue;
                }
                if (char.IsWhiteSpace(c))
                {
                    i++;
                    continue;
                }
                if (c == '#')
                {
                    while (i < source.Length && source[i] != '\n') i++;
                    continue;
                }
                if (char.IsDigit(c))
                {
                    int start = i;
                    while (i < source.Length && (char.IsDigit(source[i]) || source[i] == '.')) i++;
                    string text = source.Substring(start, i - start);
                    if (!double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double value))
                        throw new ScriptError($"'{text}' is not a number", line);
                    tokens.Add(new Token(TokenKind.Number, text, line, value));
                    continue;
                }
                if (char.IsLetter(c) || c == '_')
                {
                    int start = i;
                    while (i < source.Length && (char.IsLetterOrDigit(source[i]) || source[i] == '_')) i++;
                    string word = source.Substring(start, i - start);
                    tokens.Add(new Token(Keywords.TryGetValue(word, out var keyword) ? keyword : TokenKind.Identifier, word, line));
                    continue;
                }
                if (c == '"')
                {
                    int start = ++i;
                    while (i < source.Length && source[i] != '"' && source[i] != '\n') i++;
                    if (i >= source.Length || source[i] != '"') throw new ScriptError("A text in quotes is not closed", line);
                    tokens.Add(new Token(TokenKind.String, source.Substring(start, i - start), line));
                    i++;
                    continue;
                }
                char next = i + 1 < source.Length ? source[i + 1] : '\0';
                TokenKind kind;
                int length = 1;
                switch (c)
                {
                    case '(': kind = TokenKind.LeftParen; break;
                    case ')': kind = TokenKind.RightParen; break;
                    case '{': kind = TokenKind.LeftBrace; break;
                    case '}': kind = TokenKind.RightBrace; break;
                    case ',': kind = TokenKind.Comma; break;
                    case '+': kind = TokenKind.Plus; break;
                    case '-': kind = TokenKind.Minus; break;
                    case '*': kind = TokenKind.Star; break;
                    case '/': kind = TokenKind.Slash; break;
                    case '%': kind = TokenKind.Percent; break;
                    case '=': kind = next == '=' ? TokenKind.Equal : TokenKind.Assign; length = next == '=' ? 2 : 1; break;
                    case '<': kind = next == '=' ? TokenKind.LessEqual : TokenKind.Less; length = next == '=' ? 2 : 1; break;
                    case '>': kind = next == '=' ? TokenKind.GreaterEqual : TokenKind.Greater; length = next == '=' ? 2 : 1; break;
                    case '!':
                        if (next != '=') throw new ScriptError("'!' on its own means nothing: use 'not', or '!=' for 'not equal'", line);
                        kind = TokenKind.NotEqual;
                        length = 2;
                        break;
                    default: throw new ScriptError($"Unexpected character '{c}'", line);
                }
                tokens.Add(new Token(kind, source.Substring(i, length), line));
                i += length;
            }
            tokens.Add(new Token(TokenKind.End, "", line));
            return tokens;
        }
    }

    // ------------------------------------------------------------------ syntax tree

    public abstract class Node
    {
        public int Line;
    }

    public abstract class Expr : Node { }
    public sealed class Literal : Expr { public object Value; }
    public sealed class Variable : Expr { public string Name; }
    public sealed class Unary : Expr { public TokenKind Op; public Expr Operand; }
    public sealed class Binary : Expr { public TokenKind Op; public Expr Left, Right; }
    public sealed class Call : Expr { public string Name; public List<Expr> Arguments; }

    public abstract class Stmt : Node { }
    public sealed class ExprStmt : Stmt { public Expr Expression; }
    public sealed class Assign : Stmt { public string Name; public Expr Value; }
    public sealed class IfStmt : Stmt { public Expr Condition; public List<Stmt> Then, Else; }
    public sealed class WhileStmt : Stmt { public Expr Condition; public List<Stmt> Body; }
    public sealed class ReturnStmt : Stmt { public Expr Value; }
    public sealed class FunctionDef : Stmt { public string Name; public List<string> Parameters; public List<Stmt> Body; }

    /// <summary>
    ///     Recursive descent, one method per precedence level, lowest first:
    ///     or → and → not → comparison → + − → * / % → unary − → call or primary
    /// </summary>
    public sealed class Parser
    {
        readonly List<Token> tokens;
        int position;

        Parser(List<Token> tokens) => this.tokens = tokens;

        public static List<Stmt> Parse(string source) => new Parser(Lexer.Tokenize(source)).Program();

        Token Peek => tokens[position];
        Token PeekNext => tokens[Math.Min(position + 1, tokens.Count - 1)];

        bool Match(TokenKind kind)
        {
            if (Peek.Kind != kind) return false;
            position++;
            return true;
        }

        Token Expect(TokenKind kind, string what)
        {
            if (Peek.Kind != kind) throw new ScriptError($"Expected {what} but found {Peek}", Peek.Line);
            return tokens[position++];
        }

        List<Stmt> Program()
        {
            var statements = new List<Stmt>();
            while (Peek.Kind != TokenKind.End) statements.Add(Statement());
            return statements;
        }

        List<Stmt> Block()
        {
            Expect(TokenKind.LeftBrace, "'{'");
            var statements = new List<Stmt>();
            while (Peek.Kind != TokenKind.RightBrace)
            {
                if (Peek.Kind == TokenKind.End) throw new ScriptError("A block is missing its closing '}'", Peek.Line);
                statements.Add(Statement());
            }
            position++;
            return statements;
        }

        Stmt Statement()
        {
            int line = Peek.Line;
            switch (Peek.Kind)
            {
                case TokenKind.Def:
                {
                    position++;
                    string name = Expect(TokenKind.Identifier, "a function name").Text;
                    Expect(TokenKind.LeftParen, "'(' after the function name");
                    var parameters = new List<string>();
                    if (Peek.Kind != TokenKind.RightParen)
                        do
                        {
                            string p = Expect(TokenKind.Identifier, "a parameter name").Text;
                            if (parameters.Contains(p)) throw new ScriptError($"Parameter '{p}' appears twice", line);
                            parameters.Add(p);
                        } while (Match(TokenKind.Comma));
                    Expect(TokenKind.RightParen, "')' after the parameters");
                    return new FunctionDef { Name = name, Parameters = parameters, Body = Block(), Line = line };
                }
                case TokenKind.If:
                    return If();
                case TokenKind.While:
                    position++;
                    return new WhileStmt { Condition = Expression(), Body = Block(), Line = line };
                case TokenKind.Return:
                {
                    position++;
                    // A value follows only if it starts on the same line
                    Expr value = Peek.Line == line && StartsExpression(Peek.Kind) ? Expression() : null;
                    return new ReturnStmt { Value = value, Line = line };
                }
                case TokenKind.Identifier when PeekNext.Kind == TokenKind.Assign:
                {
                    string name = tokens[position].Text;
                    position += 2;
                    return new Assign { Name = name, Value = Expression(), Line = line };
                }
                default:
                    return new ExprStmt { Expression = Expression(), Line = line };
            }
        }

        static bool StartsExpression(TokenKind kind) =>
            kind == TokenKind.Number || kind == TokenKind.String || kind == TokenKind.Identifier || kind == TokenKind.True ||
            kind == TokenKind.False || kind == TokenKind.LeftParen || kind == TokenKind.Minus || kind == TokenKind.Not;

        Stmt If()
        {
            int line = Peek.Line;
            Expect(TokenKind.If, "'if'");
            var statement = new IfStmt { Condition = Expression(), Then = Block(), Line = line };
            if (Match(TokenKind.Else))
                statement.Else = Peek.Kind == TokenKind.If ? new List<Stmt> { If() } : Block();
            return statement;
        }

        Expr Expression() => Or();

        Expr Or()
        {
            var left = And();
            while (Peek.Kind == TokenKind.Or)
            {
                var op = tokens[position++];
                left = new Binary { Op = op.Kind, Left = left, Right = And(), Line = op.Line };
            }
            return left;
        }

        Expr And()
        {
            var left = NotExpr();
            while (Peek.Kind == TokenKind.And)
            {
                var op = tokens[position++];
                left = new Binary { Op = op.Kind, Left = left, Right = NotExpr(), Line = op.Line };
            }
            return left;
        }

        Expr NotExpr()
        {
            if (Peek.Kind != TokenKind.Not) return Comparison();
            var op = tokens[position++];
            return new Unary { Op = TokenKind.Not, Operand = NotExpr(), Line = op.Line };
        }

        Expr Comparison()
        {
            var left = Sum();
            while (Peek.Kind >= TokenKind.Equal && Peek.Kind <= TokenKind.GreaterEqual)
            {
                var op = tokens[position++];
                left = new Binary { Op = op.Kind, Left = left, Right = Sum(), Line = op.Line };
            }
            return left;
        }

        Expr Sum()
        {
            var left = Product();
            while (Peek.Kind == TokenKind.Plus || Peek.Kind == TokenKind.Minus)
            {
                var op = tokens[position++];
                left = new Binary { Op = op.Kind, Left = left, Right = Product(), Line = op.Line };
            }
            return left;
        }

        Expr Product()
        {
            var left = Negation();
            while (Peek.Kind == TokenKind.Star || Peek.Kind == TokenKind.Slash || Peek.Kind == TokenKind.Percent)
            {
                var op = tokens[position++];
                left = new Binary { Op = op.Kind, Left = left, Right = Negation(), Line = op.Line };
            }
            return left;
        }

        Expr Negation()
        {
            if (Peek.Kind != TokenKind.Minus) return Primary();
            var op = tokens[position++];
            return new Unary { Op = TokenKind.Minus, Operand = Negation(), Line = op.Line };
        }

        Expr Primary()
        {
            var token = Peek;
            position++;
            switch (token.Kind)
            {
                case TokenKind.Number: return new Literal { Value = token.Number, Line = token.Line };
                case TokenKind.String: return new Literal { Value = token.Text, Line = token.Line };
                case TokenKind.True: return new Literal { Value = true, Line = token.Line };
                case TokenKind.False: return new Literal { Value = false, Line = token.Line };
                case TokenKind.LeftParen:
                {
                    var inner = Expression();
                    Expect(TokenKind.RightParen, "')'");
                    return inner;
                }
                case TokenKind.Identifier:
                    if (!Match(TokenKind.LeftParen)) return new Variable { Name = token.Text, Line = token.Line };
                    var arguments = new List<Expr>();
                    if (Peek.Kind != TokenKind.RightParen)
                        do arguments.Add(Expression());
                        while (Match(TokenKind.Comma));
                    Expect(TokenKind.RightParen, $"')' to close the call to {token.Text}");
                    return new Call { Name = token.Text, Arguments = arguments, Line = token.Line };
                default:
                    throw new ScriptError($"Expected a value but found {token}", token.Line);
            }
        }
    }

    public static class Values
    {
        public static string Show(object value) => value switch
        {
            null => "nothing",
            bool b => b ? "true" : "false",
            double d => d.ToString("0.######", CultureInfo.InvariantCulture),
            _ => value.ToString(),
        };

        public static string TypeName(object value) => value switch
        {
            null => "nothing",
            bool _ => "a true/false",
            double _ => "a number",
            _ => "a text",
        };

        public static string Join(IEnumerable<object> values)
        {
            var sb = new StringBuilder();
            foreach (var v in values)
            {
                if (sb.Length > 0) sb.Append(' ');
                sb.Append(Show(v));
            }
            return sb.ToString();
        }
    }
}
