// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;

namespace Gameplay.ProgrammingGame
{
    public enum Op
    {
        Constant,           // push constants[A]
        LoadLocal, StoreLocal,   // slot A of the current frame
        LoadGlobal, StoreGlobal, // global A
        Pop, Duplicate,
        Add, Subtract, Multiply, Divide, Modulo, Negate, Not,
        Equal, NotEqual, Less, LessEqual, Greater, GreaterEqual,
        Jump,               // to A
        JumpIfFalse,        // pop; to A if false
        JumpIfTrueKeep,     // to A if the top is true, leaving it; else pop it (for 'or')
        JumpIfFalseKeep,    // to A if the top is false, leaving it; else pop it (for 'and')
        Call,               // function A with B arguments
        CallNative,         // native named constants[A] with B arguments
        Return,
        Halt,
    }

    public struct Instruction
    {
        public Op Op;
        public int A, B;
        public int Line;

        public override string ToString() => $"{Line,3}  {Op,-15} {A,4} {B,3}";
    }

    public sealed class Function
    {
        public string Name;
        public int Arity;
        public int Locals; // parameters included
        public readonly List<Instruction> Code = new List<Instruction>();
    }

    /// <summary> A compiled program: functions (0 is the top level), constants and global names </summary>
    public sealed class Program
    {
        public readonly List<Function> Functions = new List<Function>();
        public readonly List<object> Constants = new List<object>();
        public readonly List<string> Globals = new List<string>();

        public int InstructionCount
        {
            get
            {
                int n = 0;
                foreach (var f in Functions) n += f.Code.Count;
                return n;
            }
        }
    }

    /// <summary>
    ///     Turns the syntax tree into stack-machine code. Names are resolved here, once: a name is a parameter or
    ///     local of the function it is in, else a global; assigning a name that is neither makes it (a local inside a
    ///     function, a global at the top level). Using a name before anything gives it a value is a compile error.
    ///     Functions are called by name and may be defined after they are used; anything else called is left to the
    ///     host at run time
    /// </summary>
    public sealed class Compiler
    {
        readonly Program program = new Program();
        readonly Dictionary<string, int> functionIndex = new Dictionary<string, int>();
        readonly Dictionary<string, int> globalIndex = new Dictionary<string, int>();
        Dictionary<string, int> locals; // null at the top level
        Function current;

        public static Program Compile(string source) => new Compiler().Build(Parser.Parse(source));

        Program Build(List<Stmt> statements)
        {
            var top = new Function { Name = "(top level)" };
            program.Functions.Add(top);
            // Register every function first, so calls may come before definitions
            var definitions = new List<FunctionDef>();
            foreach (var s in statements)
                if (s is FunctionDef def)
                {
                    if (functionIndex.ContainsKey(def.Name)) throw new ScriptError($"Function '{def.Name}' is defined twice", def.Line);
                    functionIndex[def.Name] = program.Functions.Count;
                    program.Functions.Add(new Function { Name = def.Name, Arity = def.Parameters.Count });
                    definitions.Add(def);
                }
            // Top level first, so functions see the globals it makes wherever they appear
            current = top;
            foreach (var s in statements)
                if (!(s is FunctionDef)) Statement(s);
            Emit(Op.Halt, 0, 0, statements.Count > 0 ? statements[statements.Count - 1].Line : 1);

            foreach (var def in definitions)
            {
                current = program.Functions[functionIndex[def.Name]];
                locals = new Dictionary<string, int>();
                foreach (var p in def.Parameters) locals[p] = locals.Count;
                foreach (var s in def.Body) Statement(s);
                Emit(Op.Constant, ConstantIndex(null), 0, def.Line);
                Emit(Op.Return, 0, 0, def.Line);
                current.Locals = locals.Count;
                locals = null;
            }
            return program;
        }

        int Emit(Op op, int a, int b, int line)
        {
            current.Code.Add(new Instruction { Op = op, A = a, B = b, Line = line });
            return current.Code.Count - 1;
        }

        void PatchTo(int at, int target)
        {
            var instruction = current.Code[at];
            instruction.A = target;
            current.Code[at] = instruction;
        }

        int Here => current.Code.Count;

        int ConstantIndex(object value)
        {
            for (int i = 0; i < program.Constants.Count; i++)
                if (Equals(program.Constants[i], value)) return i;
            program.Constants.Add(value);
            return program.Constants.Count - 1;
        }

        void Statement(Stmt statement)
        {
            switch (statement)
            {
                case ExprStmt s:
                    Expression(s.Expression);
                    Emit(Op.Pop, 0, 0, s.Line);
                    break;
                case Assign s:
                    Expression(s.Value);
                    if (locals != null && (locals.ContainsKey(s.Name) || !globalIndex.ContainsKey(s.Name)))
                    {
                        if (!locals.TryGetValue(s.Name, out int slot)) locals[s.Name] = slot = locals.Count;
                        Emit(Op.StoreLocal, slot, 0, s.Line);
                    }
                    else
                    {
                        if (!globalIndex.TryGetValue(s.Name, out int index))
                        {
                            globalIndex[s.Name] = index = program.Globals.Count;
                            program.Globals.Add(s.Name);
                        }
                        Emit(Op.StoreGlobal, index, 0, s.Line);
                    }
                    break;
                case IfStmt s:
                {
                    Expression(s.Condition);
                    int skipThen = Emit(Op.JumpIfFalse, -1, 0, s.Line);
                    foreach (var t in s.Then) Statement(t);
                    if (s.Else == null)
                    {
                        PatchTo(skipThen, Here);
                        break;
                    }
                    int skipElse = Emit(Op.Jump, -1, 0, s.Line);
                    PatchTo(skipThen, Here);
                    foreach (var e in s.Else) Statement(e);
                    PatchTo(skipElse, Here);
                    break;
                }
                case WhileStmt s:
                {
                    int start = Here;
                    Expression(s.Condition);
                    int exit = Emit(Op.JumpIfFalse, -1, 0, s.Line);
                    foreach (var b in s.Body) Statement(b);
                    Emit(Op.Jump, start, 0, s.Line);
                    PatchTo(exit, Here);
                    break;
                }
                case ReturnStmt s:
                    if (locals == null)
                    {
                        // At the top level, return ends the program
                        Emit(Op.Halt, 0, 0, s.Line);
                        break;
                    }
                    if (s.Value != null) Expression(s.Value);
                    else Emit(Op.Constant, ConstantIndex(null), 0, s.Line);
                    Emit(Op.Return, 0, 0, s.Line);
                    break;
                case FunctionDef s:
                    throw new ScriptError($"Functions can only be defined at the top level ('{s.Name}')", s.Line);
            }
        }

        void Expression(Expr expression)
        {
            switch (expression)
            {
                case Literal e:
                    Emit(Op.Constant, ConstantIndex(e.Value), 0, e.Line);
                    break;
                case Variable e:
                    if (locals != null && locals.TryGetValue(e.Name, out int slot)) Emit(Op.LoadLocal, slot, 0, e.Line);
                    else if (globalIndex.TryGetValue(e.Name, out int index)) Emit(Op.LoadGlobal, index, 0, e.Line);
                    else throw new ScriptError($"'{e.Name}' has no value yet: give it one first, like {e.Name} = 0", e.Line);
                    break;
                case Unary e:
                    Expression(e.Operand);
                    Emit(e.Op == TokenKind.Not ? Op.Not : Op.Negate, 0, 0, e.Line);
                    break;
                case Binary e when e.Op == TokenKind.And || e.Op == TokenKind.Or:
                {
                    // Short circuit: the right side only runs if the left does not decide
                    Expression(e.Left);
                    int jump = Emit(e.Op == TokenKind.And ? Op.JumpIfFalseKeep : Op.JumpIfTrueKeep, -1, 0, e.Line);
                    Expression(e.Right);
                    PatchTo(jump, Here);
                    break;
                }
                case Binary e:
                    Expression(e.Left);
                    Expression(e.Right);
                    Emit(e.Op switch
                    {
                        TokenKind.Plus => Op.Add,
                        TokenKind.Minus => Op.Subtract,
                        TokenKind.Star => Op.Multiply,
                        TokenKind.Slash => Op.Divide,
                        TokenKind.Percent => Op.Modulo,
                        TokenKind.Equal => Op.Equal,
                        TokenKind.NotEqual => Op.NotEqual,
                        TokenKind.Less => Op.Less,
                        TokenKind.LessEqual => Op.LessEqual,
                        TokenKind.Greater => Op.Greater,
                        _ => Op.GreaterEqual,
                    }, 0, 0, e.Line);
                    break;
                case Call e:
                    foreach (var a in e.Arguments) Expression(a);
                    if (functionIndex.TryGetValue(e.Name, out int function))
                    {
                        int arity = program.Functions[function].Arity;
                        if (arity != e.Arguments.Count)
                            throw new ScriptError($"{e.Name} takes {arity} value{(arity == 1 ? "" : "s")} but was given {e.Arguments.Count}", e.Line);
                        Emit(Op.Call, function, e.Arguments.Count, e.Line);
                    }
                    else Emit(Op.CallNative, ConstantIndex(e.Name), e.Arguments.Count, e.Line);
                    break;
            }
        }
    }

    /// <summary> What the program can ask of the world it runs in </summary>
    public interface IHost
    {
        /// <summary>
        ///     Run a built-in. Return false if there is no such built-in. Set <paramref name="pause"/> when the call
        ///     takes time in the world (a move): the machine stops after it until it is resumed
        /// </summary>
        bool TryCall(string name, object[] arguments, int line, out object result, out bool pause);
    }

    public enum MachineState { Ready, Running, Paused, Finished, Failed }

    /// <summary>
    ///     A stack machine that runs a compiled program a slice at a time: Run(budget) executes at most that many
    ///     instructions and returns, so an endless loop in the player's code never freezes the game
    /// </summary>
    public sealed class VirtualMachine
    {
        struct Frame
        {
            public Function Function;
            public int Ip;
            public int Base; // stack index of local slot 0
        }

        public const int MaxDepth = 200;

        readonly Program program;
        readonly IHost host;
        readonly List<object> stack = new List<object>();
        readonly List<Frame> frames = new List<Frame>();
        readonly object[] globals;
        public MachineState State { get; private set; } = MachineState.Ready;
        public ScriptError Error { get; private set; }
        public long Executed { get; private set; }
        public int CurrentLine { get; private set; }
        public int Depth => frames.Count;

        public VirtualMachine(Program program, IHost host)
        {
            this.program = program;
            this.host = host;
            globals = new object[program.Globals.Count];
            frames.Add(new Frame { Function = program.Functions[0] });
        }

        /// <summary> Runs until the budget is spent, a built-in pauses, the program ends, or it fails </summary>
        public MachineState Run(int budget)
        {
            if (State == MachineState.Finished || State == MachineState.Failed) return State;
            State = MachineState.Running;
            try
            {
                for (int i = 0; i < budget; i++)
                {
                    if (!Step()) return State;
                }
            }
            catch (ScriptError error)
            {
                Error = error;
                State = MachineState.Failed;
            }
            return State;
        }

        object Pop()
        {
            var v = stack[stack.Count - 1];
            stack.RemoveAt(stack.Count - 1);
            return v;
        }

        object Top => stack[stack.Count - 1];

        double Number(object v, string what, int line) =>
            v is double d ? d : throw new ScriptError($"{what} needs numbers, not {Values.TypeName(v)} ({Values.Show(v)})", line);

        static bool Truthy(object v, int line) =>
            v is bool b ? b : throw new ScriptError($"A condition must be true or false, not {Values.TypeName(v)} ({Values.Show(v)})", line);

        /// <summary> One instruction; false when the machine stops (pause, end or failure) </summary>
        bool Step()
        {
            var frame = frames[frames.Count - 1];
            var code = frame.Function.Code;
            var instruction = code[frame.Ip++];
            frames[frames.Count - 1] = frame;
            CurrentLine = instruction.Line;
            Executed++;
            int line = instruction.Line;
            switch (instruction.Op)
            {
                case Op.Constant: stack.Add(program.Constants[instruction.A]); break;
                case Op.LoadLocal: stack.Add(stack[frame.Base + instruction.A]); break;
                case Op.StoreLocal: stack[frame.Base + instruction.A] = Pop(); break;
                case Op.LoadGlobal: stack.Add(globals[instruction.A]); break;
                case Op.StoreGlobal: globals[instruction.A] = Pop(); break;
                case Op.Pop: Pop(); break;
                case Op.Duplicate: stack.Add(Top); break;
                case Op.Add:
                {
                    object b = Pop(), a = Pop();
                    // + joins texts, so print("steps: " + n) works
                    if (a is string || b is string) stack.Add(Values.Show(a) + Values.Show(b));
                    else stack.Add(Number(a, "+", line) + Number(b, "+", line));
                    break;
                }
                case Op.Subtract: { double b = Number(Pop(), "-", line), a = Number(Pop(), "-", line); stack.Add(a - b); break; }
                case Op.Multiply: { double b = Number(Pop(), "*", line), a = Number(Pop(), "*", line); stack.Add(a * b); break; }
                case Op.Divide:
                {
                    double b = Number(Pop(), "/", line), a = Number(Pop(), "/", line);
                    if (b == 0) throw new ScriptError("Division by zero", line);
                    stack.Add(a / b);
                    break;
                }
                case Op.Modulo:
                {
                    double b = Number(Pop(), "%", line), a = Number(Pop(), "%", line);
                    if (b == 0) throw new ScriptError("Remainder of a division by zero", line);
                    stack.Add(a - b * Math.Floor(a / b));
                    break;
                }
                case Op.Negate: stack.Add(-Number(Pop(), "-", line)); break;
                case Op.Not: stack.Add(!Truthy(Pop(), line)); break;
                case Op.Equal: stack.Add(Equals(Pop(), Pop())); break;
                case Op.NotEqual: stack.Add(!Equals(Pop(), Pop())); break;
                case Op.Less: { double b = Number(Pop(), "<", line), a = Number(Pop(), "<", line); stack.Add(a < b); break; }
                case Op.LessEqual: { double b = Number(Pop(), "<=", line), a = Number(Pop(), "<=", line); stack.Add(a <= b); break; }
                case Op.Greater: { double b = Number(Pop(), ">", line), a = Number(Pop(), ">", line); stack.Add(a > b); break; }
                case Op.GreaterEqual: { double b = Number(Pop(), ">=", line), a = Number(Pop(), ">=", line); stack.Add(a >= b); break; }
                case Op.Jump: SetIp(instruction.A); break;
                case Op.JumpIfFalse: if (!Truthy(Pop(), line)) SetIp(instruction.A); break;
                case Op.JumpIfTrueKeep:
                    if (Truthy(Top, line)) SetIp(instruction.A);
                    else Pop();
                    break;
                case Op.JumpIfFalseKeep:
                    if (!Truthy(Top, line)) SetIp(instruction.A);
                    else Pop();
                    break;
                case Op.Call:
                {
                    if (frames.Count >= MaxDepth) throw new ScriptError($"Too many calls inside calls (over {MaxDepth}): does a function call itself forever?", line);
                    var function = program.Functions[instruction.A];
                    int start = stack.Count - instruction.B;
                    for (int i = function.Arity; i < function.Locals; i++) stack.Add(null);
                    frames.Add(new Frame { Function = function, Base = start });
                    break;
                }
                case Op.CallNative:
                {
                    var name = (string)program.Constants[instruction.A];
                    var arguments = new object[instruction.B];
                    for (int i = instruction.B - 1; i >= 0; i--) arguments[i] = Pop();
                    if (!host.TryCall(name, arguments, line, out object result, out bool pause))
                        throw new ScriptError($"There is no function called '{name}'", line);
                    stack.Add(result);
                    if (pause)
                    {
                        State = MachineState.Paused;
                        return false;
                    }
                    break;
                }
                case Op.Return:
                {
                    object result = Pop();
                    stack.RemoveRange(frame.Base, stack.Count - frame.Base);
                    frames.RemoveAt(frames.Count - 1);
                    stack.Add(result);
                    break;
                }
                case Op.Halt:
                    State = MachineState.Finished;
                    return false;
            }
            return true;
        }

        void SetIp(int ip)
        {
            var frame = frames[frames.Count - 1];
            frame.Ip = ip;
            frames[frames.Count - 1] = frame;
        }

        public object Global(string name)
        {
            int i = program.Globals.IndexOf(name);
            return i >= 0 ? globals[i] : null;
        }
    }
}
