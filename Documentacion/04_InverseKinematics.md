# 04 · Cinemática inversa

Escena `IK_InverseKinematics` · código en `Project/Assets/04_InverseKinematics`.

## Idea

Dos brazos iguales de seis huesos persiguen el mismo objetivo, cada uno con un método. Debajo, un andador de
cuatro patas coloca los pies sobre un terreno ondulado. Todo en 2D, en C# puro (`Scripts/Core`).

## FABRIK

Aristidou y Lasenby (2011). Solo posiciones, sin ángulos:

1. **Hacia atrás**: la punta va al objetivo; cada articulación se coloca sobre la recta hacia la siguiente, a
   la longitud de su hueso.
2. **Hacia delante**: la base vuelve a su sitio; cada articulación se coloca sobre la recta hacia la anterior.

Se repite hasta que la punta queda a menos de la tolerancia. Si el objetivo está fuera de alcance, el brazo se
estira recto hacia él en una pasada.

## CCD

*Cyclic coordinate descent*: de la última articulación a la base, se gira cada una para que la punta apunte al
objetivo. Al girar se arrastra el resto de la cadena, así que las longitudes no cambian (salvo la deriva del
redondeo, menos de 1 mm).

## Medido

197 objetivos aleatorios dentro del 95 % del alcance, tolerancia 1 mm, hasta 60 pasadas, partiendo de la
postura anterior:

| | Alcanzados | Pasadas de media |
|---|-----------|------------------|
| FABRIK | 197 | 4,2 |
| CCD | 146 | 24,5 |

CCD converge despacio cerca del borde del alcance: las articulaciones cercanas a la punta hacen casi todo el
trabajo y el brazo se enrosca desde la punta.

## Límites de articulación

Cada articulación no puede doblarse más de un ángulo respecto al hueso anterior. FABRIK lo recorta en la pasada
hacia delante; CCD, en cada giro. Con 40° y 200 objetivos (tolerancia 1 cm):

| | Alcanzados |
|---|-----------|
| FABRIK | 51 |
| CCD | 46 |

Ninguno es un solver con restricciones de verdad: recortar articulación a articulación puede atascarse lejos de
una solución que existe. Cada uno falla en objetivos distintos (la segunda captura del README: CCD llega y
FABRIK se queda a 36 cm). Mi primera ayuda decía que CCD se enroscaba con límites y FABRIK no; al medirlo no era
así y la cambié.

## Dos huesos: rodilla exacta

Para una pierna basta la ley de los cosenos: con la cadera, el pie y las dos longitudes, el ángulo en la cadera es
`acos((a² + d² − b²) / (2 a d))`. El signo elige hacia qué lado dobla la rodilla. Fuera de alcance, la pierna
queda recta hacia el pie.

## Andador

- El cuerpo avanza a velocidad constante. Su altura es la media del suelo bajo sus extremos más 2 m, y su
  inclinación sale de la pendiente entre ellos.
- Cada pie tiene un **punto de reposo** bajo su cadera, un poco adelantado.
- Un pie apoyado no se mueve. Cuando queda a más de 0,7 m de su reposo, da un paso, pero solo si la otra pareja
  tiene los dos pies en el suelo. Las parejas son diagonales.
- El paso dura 0,28 s, con suavizado `s²(3 − 2s)` y un arco senoidal de 0,55 m. Aterriza por delante del reposo
  lo que avanza el cuerpo durante el paso.

## Tests (`Gameplay.InverseKinematics.Tests`)

- FABRIK alcanza los 197 objetivos y CCD más del 60 %; FABRIK con un tercio de las pasadas o menos. Longitudes y
  base intactas.
- Fuera de alcance: cadena recta hacia el objetivo, y FABRIK en una pasada.
- Con límites de 40°: ninguna articulación se pasa, y ambos alcanzan algunos objetivos.
- Dos huesos: el pie en el objetivo, longitudes exactas, rodilla en el lado pedido, recta fuera de alcance.
- Andador, 10 s: siempre dos pies en el suelo; los apoyados están sobre el suelo y no resbalan; todos dan pasos.

## Ideas tomadas

Sebastian Lague, *Cloth and IK Test* (`R05`); A. Aristidou y J. Lasenby, *FABRIK: A fast, iterative solver for
the Inverse Kinematics problem* (2011).
