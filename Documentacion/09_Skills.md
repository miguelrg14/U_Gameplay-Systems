# 09 · Habilidades y estrellas

Escena `SK_Skills` · código en `Project/Assets/09_Skills`.

## Idea

La progresión completa de un héroe de rol: se mejora **haciendo**. Usar una habilidad la sube, subir habilidades sube el
nivel, y cada nivel da una estrella para una de nueve constelaciones. Debajo, un camino donde todo eso se gana y se nota.

## Piezas

- **Habilidad**: de 10 a 100. Subir al nivel siguiente cuesta `6 + 0,42 · n^1,55`.
- **Nivel**: subir una habilidad a `n` da `n` puntos; el nivel siguiente pide `60 + 22 · nivel`. Así una habilidad alta pesa más.
- **Rutina**: repetir lo mismo enseña `1 / (1 + veces² / 90)`. Hacer otras cosas lo recupera. Un golpe cuenta como un quinto
  de encuentro, así un combate largo no se castiga a sí mismo.
- **Estrella** (`Perk`): rangos con su requisito, una o varias bonificaciones y de qué estrellas cuelga (vale cualquiera).
- **Bonificación**: atributo, operación, cantidad y **cuándo** cuenta (sin ser visto, herido, primer golpe, bestias, muertos).

## Nada se guarda

Ningún número de la ficha se almacena. `Value(stat, situación)` lo suma cada vez desde las estrellas, los niveles y las
habilidades, y `Sources` da las líneas de esa suma. Dos consecuencias:

- Devolver una estrella no deja resto. No se puede si otra se queda sin camino: se recorre el grafo desde las raíces.
- El panel explica de dónde sale cada número sin código aparte.

## Un héroe en una línea

`Code()` empaqueta habilidades, reparto y rangos (tres bits por estrella) en base64, con suma de comprobación. `FromCode`
rechaza lo que no se podría conseguir jugando: rangos sin habilidad, estrellas sin camino o más puntos que niveles.

## Medido

Media hora de camino, cuatro semillas, con y sin gastar estrellas:

| | Millas con estrellas | Sin ellas | Nivel |
|---|---|---|---|
| Guerrero | 536 | 175 | 29,5 |
| Arquero | 368 | 171 | 21,8 |
| Mago | 430 | 161 | 22,3 |
| Ladrón | 350 | 172 | 31,0 |
| De todo | 350 | 162 | 27,5 |

El peligro sube con las millas y no con el nivel del héroe: si le siguiera, mejorar no serviría de nada.

**Pendiente**: el guerrero llega más lejos que el resto; bloquear pesa demasiado aun con el tope del 40 %.

## Referencias

- Ian Schreiber y Brenda Romero, *Game Balance*.
- Epic Games, *Gameplay Ability System*.
