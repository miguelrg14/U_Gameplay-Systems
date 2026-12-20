// Miguel Rodríguez Gallego
using System.Collections.Generic;
using NUnit.Framework;

namespace Gameplay.ProgrammingGame.Tests
{
    public class ProgrammingGameTests
    {
        /// <summary> A host with print and a counter of calls to probe(), which also returns true </summary>
        sealed class TestHost : IHost
        {
            public readonly List<string> Output = new List<string>();
            public int Probes;

            public bool TryCall(string name, object[] arguments, int line, out object result, out bool pause)
            {
                result = null;
                pause = false;
                if (name == "print") Output.Add(Values.Join(arguments));
                else if (name == "probe")
                {
                    Probes++;
                    result = true;
                }
                else if (name == "wait") pause = true;
                else return false;
                return true;
            }
        }

        static (VirtualMachine vm, TestHost host) Run(string source, int budget = 1_000_000)
        {
            var host = new TestHost();
            var vm = new VirtualMachine(Compiler.Compile(source), host);
            while (vm.Run(budget) == MachineState.Paused) { }
            return (vm, host);
        }

        static string Print(string expression)
        {
            var (vm, host) = Run($"print({expression})");
            Assert.AreEqual(MachineState.Finished, vm.State, vm.Error?.ToString());
            return host.Output[0];
        }

        [Test]
        public void ArithmeticAndLogicFollowTheUsualPrecedence()
        {
            Assert.AreEqual("7", Print("1 + 2 * 3"));
            Assert.AreEqual("9", Print("(1 + 2) * 3"));
            Assert.AreEqual("-2", Print("-5 + 3"));
            Assert.AreEqual("2", Print("-7 % 3"), "remainder is never negative for a positive divisor");
            Assert.AreEqual("2.5", Print("10 / 4"));
            Assert.AreEqual("true", Print("1 + 1 == 2 and not 3 < 2"));
            Assert.AreEqual("true", Print("false or 2 >= 2"));
            Assert.AreEqual("steps: 4", Print("\"steps: \" + 4"));
        }

        [Test]
        public void AndAndOrSkipTheRightSideWhenTheLeftDecides()
        {
            var (vm, host) = Run("a = false and probe()  b = true or probe()  c = true and probe()  print(a, b, c)");
            Assert.AreEqual(MachineState.Finished, vm.State, vm.Error?.ToString());
            Assert.AreEqual(1, host.Probes, "only the last probe runs");
            Assert.AreEqual("false true true", host.Output[0]);
        }

        [Test]
        public void LoopsFunctionsAndRecursionWork()
        {
            var (vm, host) = Run(@"
def fib(n) {
  if n < 2 { return n }
  return fib(n - 1) + fib(n - 2)
}
def sum_to(n) {
  total = 0
  i = 1
  while i <= n {
    total = total + i
    i = i + 1
  }
  return total
}
counter = 0
def bump() { counter = counter + 1 }   # assigns the global, which already exists
bump() bump() bump()
print(fib(15), sum_to(100), counter)
x = 5
if x > 10 { print(""big"") } else if x > 3 { print(""middle"") } else { print(""small"") }");
            Assert.AreEqual(MachineState.Finished, vm.State, vm.Error?.ToString());
            Assert.AreEqual("610 5050 3", host.Output[0]);
            Assert.AreEqual("middle", host.Output[1]);
            Assert.AreEqual(0, vm.Depth - 1, "every call returned");
        }

        [Test]
        public void MistakesAreReportedWithTheirLine()
        {
            void Fails(string source, int line, string words)
            {
                ScriptError error = null;
                try
                {
                    var (vm, _) = Run(source);
                    error = vm.Error;
                }
                catch (ScriptError compileError)
                {
                    error = compileError;
                }
                Assert.IsNotNull(error, source);
                Assert.AreEqual(line, error.Line, error.ToString());
                StringAssert.Contains(words, error.Message);
            }

            Fails("x = 1\ny = (2 + 3\nprint(y)", 3, "Expected ')'");
            Fails("a = 1\nprint(b)", 2, "'b' has no value");
            Fails("while true {\n  x = 1\n", 3, "closing '}'");
            Fails("a = 0\n\nb = 4 / a", 3, "Division by zero");
            Fails("if 3 { print(1) }", 1, "true or false");
            Fails("x = \"a\" * 2", 1, "needs numbers");
            Fails("jump()", 1, "no function called 'jump'");
            Fails("def f(a) { return a }\nf(1, 2)", 2, "takes 1 value");
            Fails("def f() { return f() }\nf()", 1, "calls inside calls");
            Fails("x = 3 $ 4", 1, "Unexpected character");
        }

        [Test]
        public void AnEndlessLoopRunsInSlicesAndNeverHangs()
        {
            var host = new TestHost();
            var vm = new VirtualMachine(Compiler.Compile("n = 0\nwhile true { n = n + 1 }"), host);
            for (int frame = 0; frame < 10; frame++) Assert.AreEqual(MachineState.Running, vm.Run(5000));
            Assert.AreEqual(50000, vm.Executed);
            Assert.Greater((double)vm.Global("n"), 5000.0);

            // A built-in that takes time pauses the machine right after it
            vm = new VirtualMachine(Compiler.Compile("wait()\nprint(1)"), host);
            Assert.AreEqual(MachineState.Paused, vm.Run(1000));
            Assert.AreEqual(1, vm.CurrentLine);
            Assert.AreEqual(MachineState.Finished, vm.Run(1000));
        }

        [Test]
        public void EveryStarterProgramSolvesItsLevel()
        {
            foreach (var level in RobotWorld.Levels)
            {
                var world = new RobotWorld(level.Map);
                var vm = new VirtualMachine(Compiler.Compile(level.Starter), world);
                int slices = 0;
                while (vm.Run(10000) == MachineState.Paused && slices++ < 5000) { }
                Assert.AreEqual(MachineState.Finished, vm.State, $"{level.Name}: {vm.Error}");
                Assert.IsTrue(world.Solved, $"{level.Name}: at ({world.X}, {world.Y}), {world.GemsLeft} gems left");
                Assert.AreEqual(0, world.Bumps, $"{level.Name}: never walks into a wall");
                UnityEngine.Debug.Log($"{level.Name}: {world.Actions} actions, {vm.Executed} instructions; {string.Join(" | ", world.Output)}");
            }
        }

        [Test]
        public void TheRobotStopsAtWallsAndCountsOnlyRealGems()
        {
            var world = new RobotWorld("#####\n#>*E#\n#####");
            var vm = new VirtualMachine(Compiler.Compile(
                "a = take()\nforward()\nb = take()\nc = take()\nforward()\nd = forward()\nprint(a, b, c, d, exit(), gems_left())"), world);
            while (vm.Run(1000) == MachineState.Paused) { }
            Assert.AreEqual(MachineState.Finished, vm.State, vm.Error?.ToString());
            Assert.AreEqual("false true false false true 0", world.Output[0]);
            Assert.AreEqual(1, world.Bumps);
            Assert.AreEqual((3, 1), (world.X, world.Y));
            Assert.IsTrue(world.Solved);
        }
    }
}
