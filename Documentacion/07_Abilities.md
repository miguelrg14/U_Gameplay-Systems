# 07 · Habilidades y efectos

Escena `AB_Abilities` · código en `Project/Assets/07_Abilities`.

## Idea

Si cada hechizo pregunta por los demás ("si está congelado y no es fuego…"), el hechizo número cincuenta obliga a revisar
los otros cuarenta y nueve. Aquí nadie conoce a nadie: las habilidades, los efectos y las reacciones son datos, y las
reglas preguntan por **etiquetas**.

## Piezas

- **Etiqueta** (`Tag`): nombre con familia. Quien lleva `State.Helpless.Stunned` lleva también `State.Helpless`. Se cuentan,
  no se marcan: con dos aturdimientos a la vez, el primero que acaba no libera a nadie.
- **Atributo**: su valor siempre se calcula desde la base y lo que hay puesto. Al acabar un efecto no queda resto, como
  pasaría deshaciendo la cuenta a mano. Orden: sumas, porcentajes juntos, multiplicadores.
- **Efecto**: inmediato, con duración o periódico, con acumulaciones. Dice qué etiquetas da, cuáles lo bloquean y cuáles quita.
- **Reacción**: qué más pasa según lo que ya lleve el objetivo. Se mira antes de cambiar nada.
- **Habilidad**: coste, enfriamiento, tiempo de lanzamiento, alcance y a quién llega. Si no se puede usar, dice por qué y no cobra.

La armadura es `100 / (100 + armadura)`: cada punto alarga la vida lo mismo.

## Ejemplo

La lluvia da `Element.Wet` y quita `Element.Burning`. La escarcha congela a quien tenga `Wet` y frena al resto. El rayo
hace el doble a quien tenga `Wet` y lo aturde. Añadir otra fuente de agua no toca ninguna de las dos.

## Ensayo

*Rehearse* juega 280 combates sin dibujarlos: con todo y sin cada habilidad. Con el bot de la demo (40 por fila):

| | Ganados | Oleadas |
|---|---|---|
| Con todo | 88 % | 4,8 |
| Sin bola de fuego | 0 % | 0,3 |
| Sin rayo | 3 % | 3,9 |
| Sin esquiva | 50 % | 4,4 |
| Sin lluvia, sin escarcha o sin grito | 88 % | 4,8–4,9 |

Mide lo que vale cada una **para este bot**, no para una persona. Aun así señala el ajuste pendiente: el rayo pesa demasiado
y tres habilidades no cambian el resultado. Con 40 combates, diferencias de unos 15 puntos pueden ser azar.

## Detalles

- La simulación va a 60 pasos por segundo, separada del dibujo. La misma semilla da el mismo combate.
- Los enemigos y el bot usan `Battle.Use`, con las mismas reglas que una persona.
- El ensayo avanza 8 ms por fotograma para que la versión web siga dibujando.

## Referencias

- Epic Games, *Gameplay Ability System* (Unreal Engine).
- Dan Tan, *GASDocumentation*.
