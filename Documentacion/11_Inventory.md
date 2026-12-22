# 11 · Inventario

Escena `IV_Inventory` · código en `Project/Assets/11_Inventory`.

## Idea

Una bolsa de casillas donde cada cosa tiene su forma, cofres con botín y cosas que se hacen con otras. Solo, coge primero lo
más caro, ordena cuando algo no cabe, fabrica lo que puede y vende lo que menos paga por el sitio que ocupa.

## La bolsa

- Cada tipo guarda sus casillas para los cuatro giros. Un arco es hueco y dentro cabe otra cosa.
- `Would` dice qué pasaría al soltar algo (cabe, se junta, se cambia o no) y `Place` lo hace. La pantalla pinta el primero.
- Todo ocurre entero o no ocurre. Antes de algo que puede fallar se guarda la bolsa y, si falla, se deja como estaba.

## Ordenar

Encajar formas en una caja no tiene una respuesta perfecta rápida. Se prueban varios órdenes, primero de mayor a menor y luego
barajados, y cada pieza va donde más toca a las demás y a las paredes. Gana el que deja el rectángulo libre más grande. Si
ninguno mejora lo que había, no se mueve nada.

## Fabricar

`Plan` recorre la receta hacia atrás: si falta un lingote y se puede hacer, lo añade antes. Devuelve los pasos en orden o lo
que falta, contado en materias primas. Lo intermedio no pasa por la bolsa, así que no hace falta sitio para ello.

## Botín

- **Tablas**: método de los alias. Una tirada, sea cual sea el número de opciones. Son tablas de tablas, y la probabilidad de
  cada cosa se calcula multiplicando.
- **Suerte con memoria**: la probabilidad empieza baja y crece con cada fallo. El paso se busca por bisección para que la
  espera media sea la prometida.

## Medidas

| Qué | Resultado |
|---|---|
| 30.000 movimientos al azar entre dos bolsas | nada perdido ni duplicado |
| Mayor hueco, media de 60 bolsas | 9,6 casillas antes de ordenar, 25,5 después |
| 400.000 cosas sacadas | cada tipo dentro de 4,5 desviaciones de lo calculado |
| Fabulosas con suerte normal, un millón de tiradas | 2,00 %, espera más larga 510 |
| Fabulosas con memoria, un millón de tiradas | 2,01 %, espera más larga 187 |

## Qué queda por hacer

- Peso, además de sitio.
- Bolsas dentro de bolsas.
- Llevar puesto el equipo y que sus marcas cuenten.

## Referencias

- M. D. Vose, "A Linear Algorithm for Generating Random Numbers with a Given Distribution" (1991).
