// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;

namespace Gameplay.ProgrammingGame
{
    public sealed class Level
    {
        public string Name, Goal, Map, Starter;
    }

    /// <summary>
    ///     A grid with walls, gems and an exit, and a robot that the program drives through built-in functions.
    ///     Map characters: # wall, . floor, * gem, E exit, and ^ > v &lt; the robot facing up, right, down or left
    /// </summary>
    public sealed class RobotWorld : IHost
    {
        public static readonly (int dx, int dy)[] Directions = { (0, 1), (1, 0), (0, -1), (-1, 0) }; // up, right, down, left

        public readonly int Width, Height;
        readonly bool[,] walls;
        readonly HashSet<(int, int)> gems = new HashSet<(int, int)>();
        public readonly int TotalGems;
        public readonly (int x, int y) Exit;
        public int X { get; private set; }
        public int Y { get; private set; }
        public int Facing { get; private set; }
        public int Actions { get; private set; }
        public int Bumps { get; private set; }
        public readonly List<string> Output = new List<string>();
        public event Action<string> Acted; // forward, bump, left, right, take

        public RobotWorld(string map)
        {
            var rows = map.Replace("\r", "").Trim('\n').Split('\n');
            Height = rows.Length;
            foreach (var r in rows) Width = Math.Max(Width, r.Length);
            walls = new bool[Width, Height];
            for (int row = 0; row < Height; row++)
                for (int x = 0; x < Width; x++)
                {
                    int y = Height - 1 - row; // first row of text is the top
                    char c = x < rows[row].Length ? rows[row][x] : '#';
                    switch (c)
                    {
                        case '#': walls[x, y] = true; break;
                        case '*': gems.Add((x, y)); break;
                        case 'E': Exit = (x, y); break;
                        case '^': X = x; Y = y; Facing = 0; break;
                        case '>': X = x; Y = y; Facing = 1; break;
                        case 'v': X = x; Y = y; Facing = 2; break;
                        case '<': X = x; Y = y; Facing = 3; break;
                    }
                }
            TotalGems = gems.Count;
        }

        public bool Wall(int x, int y) => x < 0 || y < 0 || x >= Width || y >= Height || walls[x, y];
        public bool HasGem(int x, int y) => gems.Contains((x, y));
        public int GemsLeft => gems.Count;
        public bool AtExit => (X, Y) == Exit;
        public bool Solved => GemsLeft == 0 && AtExit;

        bool Blocked(int turn)
        {
            var (dx, dy) = Directions[(Facing + turn + 4) % 4];
            return Wall(X + dx, Y + dy);
        }

        public bool TryCall(string name, object[] arguments, int line, out object result, out bool pause)
        {
            result = null;
            pause = false;
            void NoArguments()
            {
                if (arguments.Length != 0) throw new ScriptError($"{name}() takes no values", line);
            }

            switch (name)
            {
                case "forward":
                    NoArguments();
                    Actions++;
                    pause = true;
                    if (Blocked(0))
                    {
                        Bumps++;
                        result = false;
                        Acted?.Invoke("bump");
                        return true;
                    }
                    X += Directions[Facing].dx;
                    Y += Directions[Facing].dy;
                    result = true;
                    Acted?.Invoke("forward");
                    return true;
                case "left":
                case "right":
                    NoArguments();
                    Actions++;
                    pause = true;
                    Facing = (Facing + (name == "left" ? 3 : 1)) % 4;
                    Acted?.Invoke(name);
                    return true;
                case "take":
                    NoArguments();
                    Actions++;
                    pause = true;
                    result = gems.Remove((X, Y));
                    Acted?.Invoke("take");
                    return true;
                // Looking costs nothing and takes no time
                case "wall": NoArguments(); result = Blocked(0); return true;
                case "wall_left": NoArguments(); result = Blocked(-1); return true;
                case "wall_right": NoArguments(); result = Blocked(1); return true;
                case "gem": NoArguments(); result = HasGem(X, Y); return true;
                case "exit": NoArguments(); result = AtExit; return true;
                case "gems_left": NoArguments(); result = (double)GemsLeft; return true;
                case "print":
                    Output.Add(Values.Join(arguments));
                    return true;
                default:
                    return false;
            }
        }

        public static readonly string[] BuiltIns =
        {
            "forward()  move one square; false if a wall is in the way",
            "left()  right()  turn on the spot",
            "take()  pick up the gem here; false if there is none",
            "wall()  wall_left()  wall_right()  is there a wall that side?",
            "gem()  exit()  is there a gem here? are we on the exit?",
            "gems_left()  print(a, b, ...)",
        };

        public static readonly Level[] Levels =
        {
            new Level
            {
                Name = "Corridor",
                Goal = "Reach the exit.",
                Map = @"
#########
#>.....##
######.##
######.##
######.##
######E##
#########",
                Starter = @"# Walk until the wall, turn, walk to the exit
while not wall() {
  forward()
}
right()
while not exit() {
  forward()
}",
            },
            new Level
            {
                Name = "Maze",
                Goal = "Reach the exit. Keep a hand on the wall.",
                Map = @"
#############
#>..#.....#.#
###.#.###.#.#
#...#...#...#
#.#####.###.#
#.....#...#.#
#####.###.#.#
#.....#...#.#
#.#####.###.#
#.......#..E#
#############",
                Starter = @"# Right-hand rule: in a maze with no loops,
# following one wall always finds the exit
steps = 0
while not exit() {
  if not wall_right() {
    right()
    forward()
  } else if not wall() {
    forward()
  } else {
    left()
  }
  steps = steps + 1
}
print(""out in"", steps, ""moves"")",
            },
            new Level
            {
                Name = "Gem field",
                Goal = "Take every gem, then stand on the exit.",
                Map = @"
##########
#>..*....#
#.*...*..#
#....*...#
#*.....*.#
#...*....#
#E.......#
##########",
                Starter = @"# Sweep the room row by row, like mowing a lawn
def sweep_row() {
  while not wall() {
    if gem() { take() }
    forward()
  }
  if gem() { take() }
}

def next_row(turn_right) {
  if turn_right { right() } else { left() }
  if wall() { return false }
  forward()
  if turn_right { right() } else { left() }
  return true
}

going_right = true
more = true
while more {
  sweep_row()
  more = next_row(going_right)
  going_right = not going_right
}
# Back along the left wall to the exit
if not going_right { left() }
while not exit() {
  if wall() { left() } else { forward() }
}",
            },
        };
    }
}
