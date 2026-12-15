# 02 · Caminos Bézier

Escena `BZ_BezierPaths` · código en `Project/Assets/02_BezierPaths`.

## Curva

Cada tramo es una Bézier cúbica:

    B(t) = (1−t)³ P0 + 3(1−t)² t P1 + 3(1−t) t² P2 + t³ P3

`BezierPath` guarda **anclas** con dos tiradores (`In`, `Out`) como desplazamientos desde el ancla. El tramo
i va del ancla i a la i+1 (en un lazo cerrado, la última vuelve a la primera). Tres modos:

| Modo | Tiradores |
|------|-----------|
| Libre | Independientes: permiten esquinas |
| Alineado | En línea recta (tangente continua), cada uno con su longitud |
| Automático | Dirección de la anterior a la siguiente ancla (tangente de Catmull-Rom); cada tirador mide una fracción (0,35) de la distancia a su vecina |

## Longitud de arco

El parámetro t no avanza a velocidad constante: donde los tiradores son cortos, los puntos se amontonan.

- **s(t)**: ∫|B′(t)| dt con Gauss-Legendre de 5 puntos, en 32 trozos por tramo. Se guarda la tabla
  acumulada.
- **t(s)**: búsqueda binaria en la tabla, interpolación lineal y 4 pasos de Newton, usando ds/dt = |B′(t)|.

Con esto:
- **Espaciado uniforme**: puntos cada `spacing` metros de curva. En un lazo cerrado el espaciado se ajusta para
  que el hueco de la costura sea igual que los demás.
- **Vagonetas** a velocidad constante: avanzan s, no t.

En la pista por defecto, hueco mayor / menor = 1,000 por longitud de arco y 2,16 por pasos iguales de t. La
vagoneta roja avanza t a ritmo constante: su velocidad real va de 4,7 a 10,3 m/s.

## Marcos para la carretera

Para tender una carretera hace falta, en cada punto, una dirección "arriba" y una "lado".

- **Frenet**: normal hacia el centro de curvatura, `B = B′ × B″`. En una recta no existe; en un punto de
  inflexión cambia de lado. En la demo la carretera se pone de canto y se da la vuelta.
- **Rotación mínima** (Wang, Jüttler, Zheng y Liu, 2008, *double reflection*): cada marco es el anterior
  llevado con el mínimo giro posible, mediante dos reflexiones:
  1. reflejar en el plano mediador del paso x₀ → x₁;
  2. reflejar en el plano que alinea la tangente reflejada con la nueva.

  No gira sobre la tangente sin motivo. En un lazo cerrado que no es plano, el marco no vuelve igual
  (holonomía); el ángulo que sobra (−21,7° en la pista) se reparte a partes iguales por todo el lazo.

Un lazo simétrico en silla tiene giro sobrante 0: sus tangentes encierran media esfera. Lo descubrí porque el
test con ese lazo daba 0; el test usa ahora un lazo irregular.

## Peine de curvatura

κ = |B′ × B″| / |B′|³. El peine dibuja un diente hacia el centro de cada curva, de longitud proporcional a κ.
Sirve para ver dónde cambia la curvatura de golpe.

## La demo

- Arrastrar anclas y tiradores en horizontal; con Mayús, en vertical.
- Mayús + clic añade un ancla; Ctrl + clic la quita.
- Marcas verdes: cada `spacing` m de curva. Marcas rojas: pasos iguales de t.
- Carretera con marcos de rotación mínima o Frenet, peine de curvatura, vagonetas.

## Tests (`Gameplay.Bezier.Tests`)

- Extremos y tangentes de un tramo; la derivada coincide con diferencias finitas.
- Un tramo recto con tiradores desiguales mide exactamente la cuerda.
- Un cuarto de círculo mide π r / 2 con error < 0,03 %.
- Su curvatura está a < 1 % de 1 / r. La cúbica no es un arco de verdad: el radio se desvía un 0,03 % y la
  curvatura un 0,6 %.
- s(t) y t(s) son inversas; t(s) es monótona.
- Espaciado uniforme a 0,1 %; pasos iguales de t varían más de 3×; la costura del lazo cuadra.
- Modos de tiradores: automático suave tras mover, alineado opuesto con su longitud, libre independiente.
- Rotación mínima mantiene plana una S plana; Frenet le da la vuelta.
- El giro sobrante de un lazo no plano se reparte en pasos pequeños e iguales.

## Idea tomada

Sebastian Lague, *Path Creator* (`R27`).
