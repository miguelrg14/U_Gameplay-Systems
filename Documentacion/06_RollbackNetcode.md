# 06 · Netcode con rollback

Escena `RB_RollbackNetcode` · código en `Project/Assets/06_RollbackNetcode`.

## El problema

En una partida en línea, lo que pulsa el otro jugador llega siempre tarde. Con 60 ms por sentido, a 60 ticks por
segundo son casi 4 ticks. Hay tres salidas, y la demo las compara con la misma partida en dos máquinas:

| Estrategia | Qué hace | Resultado con 60 ± 10 ms, 5 % de pérdida y 2 ticks de retraso |
|---|---|---|
| Esperar (*lockstep*) | No juega un tick sin las dos entradas | Correcto, pero al 56 % de la velocidad |
| Adivinar | Sigue con una suposición y no la corrige | Fluido, y en un segundo son dos partidas distintas |
| Rollback | Sigue con una suposición; si falló, vuelve a ese tick y repite | Fluido (100 %) y correcto |

Esperar también puede ir fluido si se retrasan las propias entradas lo bastante: aquí, de 5 a 7 ticks (83-117 ms)
en cada pulsación. El rollback permite dejarlo en 2 (33 ms).

## Determinismo

Solo viajan los botones, así que las dos máquinas tienen que calcular **los mismos bits**. La coma flotante puede
redondear distinto en otro procesador o compilador, y un bit basta. Por eso `Fix` guarda los números en un entero
de 64 bits con 16 de fracción, y la raíz cuadrada se saca dígito a dígito, también con enteros. Las constantes se
escriben como fracciones para que ningún float participe.

El juego es una función: `Step(ref estado, botones A, botones B)`. Sin reloj, sin azar, sin nada fuera del `struct`.
Guardar el estado es copiarlo.

## Cómo va el rollback

1. En cada tick se guarda el estado y se juega con la entrada propia y la del otro, o con la suposición: sigue
   pulsando lo último que se sabe de él (menos el impulso, que es de un solo tick).
2. Llega un paquete. Cada entrada se compara con la que se usó. Se recuerda el primer tick en que no coinciden.
3. En el siguiente tick se restaura el estado guardado de ese momento y se juega otra vez hasta el presente, todo
   dentro del mismo fotograma.
4. Un tick está **confirmado** cuando se conocen las dos entradas de todos los anteriores: ya no cambia.

Hay un límite de ticks adivinados. Pasado ese límite se espera, como en *lockstep*. De hecho, esperar es lo mismo
que un rollback con límite cero.

## La red

- Cada paquete repite todas las entradas que el otro no ha confirmado. Si uno se pierde, el siguiente trae lo mismo.
  No hay reenvíos. Son unos 15 kbit/s por jugador (sin contar las cabeceras de UDP).
- El ping sale de devolver la hora de envío, descontando el tiempo que se tuvo guardada.
- Cada paquete lleva la suma de comprobación de un tick confirmado. Si no coincide con la propia, las partidas son
  distintas y se sabe desde cuándo.

## Ir a la par

Si una máquina va por delante, solo ella adivina y solo ella sufre correcciones. Cada una calcula su ventaja y la
envía. El error de latencia es igual en las dos, así que la mitad de la diferencia es la ventaja real. Si pasa de un
tick, la que va por delante se salta uno de vez en cuando.

La primera versión usaba la ventaja sin suavizar, y el *jitter* la engañaba: se saltaban unos 180 ticks en dos
minutos cuando la deriva de los relojes pedía 14. Con una media móvil se saltan 14.

## Disimular las correcciones

La posición corregida es la buena desde el primer momento, pero el dibujo llega a ella en unos fotogramas: se guarda
el salto y se reduce exponencialmente. Con 60 ms el salto medio es de 7 cm; con 150 ms, de casi medio metro.

## Qué queda por hacer

- Más de dos jugadores, y espectadores.
- Una suposición mejor que "sigue pulsando lo mismo".
- Una red de verdad (UDP) debajo de `Wire`.
