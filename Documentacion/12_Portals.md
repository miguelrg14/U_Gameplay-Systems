# 12 · Portales

Escena `PO_Portals` · código en `Project/Assets/12_Portals`. La idea viene de un vídeo de Sebastian Lague; el dibujo, la física y las salas son propios.

## Idea

Un armario de dos metros con cuatro salas dentro que no caben en él. Las salas están lejos unas de otras; lo único que las une son las puertas.

| Sala | Qué enseña |
|---|---|
| Nave | Más grande por dentro. Se entra por el armario y se sale por la pared del fondo |
| Pasillo | Su final es su principio, pero la puerta del principio mide la mitad: cada vuelta te deja a la mitad |
| Cubo | Puertas que cambian qué es abajo: se pasa del suelo a la pared y de la pared al techo |
| Taller | Dos puertas que se ponen a mano sobre los tableros claros |

## Pasar por una puerta (`Door.cs`)

Una puerta tiene lugar, giro, alto y pareja. Un punto se pasa a coordenadas de la puerta, se gira media vuelta, se multiplica por la relación de altos y se coloca en la pareja. Con la velocidad se hace lo mismo sin la traslación.

## Cuerpos (`Body.cs`)

Un cuerpo son varias esferas que cuelgan de un punto (el ojo de la persona, o el centro de la bola). Pasa cuando pasa ese punto, y así lo que se ve no salta nunca. Cada cuerpo lleva **su propio tamaño y su propio abajo**: la gravedad, el salto y el paso se multiplican por el tamaño, de modo que al medir la mitad todo se siente igual.

La pared de una puerta no se quita. Cada esfera mira si está dentro del arco; si lo está, no choca con lo que hay detrás, y el borde del arco la empuja como si fuera una esquina.

Al salir, la persona se endereza. Ese giro y ese empujón se guardan aparte y se deshacen en medio segundo.

## Dibujo (`Eyes.cs`, `Portals.shader`)

Lo habitual es dibujar cada puerta en una textura. Aquí todo va a la misma imagen y el stencil cuenta cuántas puertas se han cruzado en cada píxel:

1. Se dibuja la sala donde el contador vale *n*.
2. El hueco de cada puerta suma uno al contador, si no lo tapa nada, y borra la profundidad.
3. Se repite todo desde el otro lado, con *n + 1*.
4. El hueco devuelve el contador a *n* y escribe su propia profundidad.

Ventajas: no se pierde nitidez con la profundidad, no hacen falta texturas y solo se pinta lo que se ve.

Detalles que importan:

- **Plano de corte**: lo que hay entre el ojo trasladado y la puerta de salida no debe verse. Se puede quitar en el panel para ver qué pasa.
- **Agujeros de verdad**: el shader de la sala descarta la pared dentro de cada arco. Con el hueco dibujado encima habría parpadeos al cruzar.
- **Hueco con fondo**: detrás del hueco hay una caja de poca profundidad. Con el ojo en el umbral, la cara delantera está demasiado cerca para dibujarse y se ve la caja.
- **A medias**: lo que está cruzando se dibuja dos veces, cada una cortada por su puerta.

## Luz (`Bake.cs`)

Al empezar se lanzan rayos desde cada trozo de pared hacia las lámparas y alrededor, y el resultado se guarda en una textura de 512. En el navegador se reparte entre fotogramas. Las bolas y la persona oscurecen lo que tienen cerca con una fórmula, sin mapas de sombra.

## Para hacer imágenes

`-poHall 0-4 -poX -poY -poZ -poYaw -poPitch -poSize S -poDepth N -poTint 1 -poCut 0 -poBalls N -poPut 1 -poStill`
