# 05 · Juego de programar

Escena `PG_ProgrammingGame` · código en `Project/Assets/05_ProgrammingGame`.

## Idea

El jugador escribe un programa en un lenguaje pequeño, propio, y un robot lo ejecuta sobre una cuadrícula:
llegar a la salida, recorrer un laberinto, recoger gemas. Lague hace algo parecido en *Coding Game*; la
estructura del intérprete sigue las ideas de *Crafting Interpreters* (Nystrom), escrito desde cero.

## El lenguaje

```
x = 1                         # asignar crea la variable
if a and not b { } else if c { } else { }
while cond { }
def f(a, b) { return a + b }  # recursión permitida
print("texto", x)             # + también une textos
```

- Sin separadores: una sentencia acaba donde empieza la siguiente.
- Tipos: número, verdadero/falso, texto. Una condición tiene que ser verdadero/falso (`if 3` es un error).
- `and` / `or` no evalúan la derecha si la izquierda ya decide.
- `%` nunca da negativo con divisor positivo (`-7 % 3 = 2`).
- `return` fuera de una función termina el programa.

## De texto a ejecución

1. **Lexer**: texto → tokens con su línea. `#` comenta hasta fin de línea.
2. **Parser** descendente recursivo, un método por nivel de precedencia (de menor a mayor): `or`, `and`,
   `not`, comparación, `+ -`, `* / %`, `-` unario, llamada o primario. Produce un árbol.
3. **Compilador** a código de una máquina de pila. Los nombres se resuelven aquí, una vez:
   - parámetro o local de la función → hueco en la pila;
   - si no, global;
   - una llamada a una función definida (antes o después) → `Call`; cualquier otra → `CallNative`, que resuelve
     el anfitrión al ejecutar.
   Primero se compila el nivel superior, para que las funciones vean sus globales estén donde estén.
   Usar un nombre que aún no tiene valor es error de compilación.
4. **Máquina virtual**: `Run(presupuesto)` ejecuta como mucho ese número de instrucciones y vuelve. Se para
   antes si una función del mundo tarda (moverse, girar, coger), si termina o si hay un error.

Los saltos de `and`/`or` dejan el valor en la pila (`JumpIfFalseKeep`, `JumpIfTrueKeep`), así no hace falta
duplicar.

## Por qué por porciones

Un `while true { }` en un intérprete que se ejecuta de una vez congela el juego. Aquí cada fotograma se dan
como mucho 20 000 instrucciones y se sigue en el siguiente. Las acciones del robot pausan la máquina, y la demo
la reanuda al ritmo de la velocidad elegida.

## Errores para jugadores

Cada error lleva su línea y dice qué hacer, no qué regla se rompió: `'b' has no value yet: give it one first,
like b = 0`, `A condition must be true or false, not a number (3)`, `Too many calls inside calls (over 200):
does a function call itself forever?`.

## El robot

Acciones (pausan): `forward()` (falso si hay pared, y cuenta un golpe), `left()`, `right()`, `take()`.
Sensores (gratis): `wall()`, `wall_left()`, `wall_right()`, `gem()`, `exit()`, `gems_left()`.

| Nivel | Programa inicial | Acciones | Instrucciones |
|-------|------------------|----------|---------------|
| Pasillo | andar hasta la pared, girar, andar hasta la salida | 10 | 63 |
| Laberinto | regla de la mano derecha | 73 | 1063 |
| Campo de gemas | barrido fila a fila con dos funciones | 65 | 555 |

## Tests (`Gameplay.ProgrammingGame.Tests`)

- Precedencia de aritmética, comparación y lógica; `%`; `+` con texto.
- `and`/`or` no evalúan la derecha si no hace falta (se cuenta con una función espía).
- Bucles, funciones, recursión (fib 15 = 610), globales desde funciones; la pila de llamadas queda vacía.
- Diez errores distintos, cada uno con su línea correcta.
- Bucle infinito: cada `Run(5000)` ejecuta exactamente 5000 instrucciones y sigue; una acción pausa.
- Cada programa inicial resuelve su nivel sin chocar.
- El robot no atraviesa paredes y solo cuenta gemas reales.

## Detalles de la demo

- Mientras el editor tiene el teclado, los atajos (H, Esc…) se ignoran: `LabInput.Typing`. Esc o un clic fuera
  devuelven el teclado.
- Las capturas del primer arranque tras compilar a veces se quedan colgadas antes de cargar la escena; el script
  de verificación lo reintenta. No pasa al abrir el juego a mano.

## Ideas tomadas

Sebastian Lague, *Coding Game* (`R07`); Robert Nystrom, *Crafting Interpreters*.
