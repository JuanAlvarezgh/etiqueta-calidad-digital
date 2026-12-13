# Bitácora de avances

Lo que se le ha agregado a la etiqueta digital y cómo resuelve el Reto 15. Frases cortas; lo más nuevo, arriba de cada grupo.

## Funciones

- **Francés:** quinto idioma, para la casa matriz del fabricante; con los términos de planta en francés (tôlerie, caisse, visa, retoucheur) y las listas de calidad traducidas.
- **La tarjeta abre la app, no el navegador:** en Android, acercarla por NFC en cualquier pantalla o leer su QR con la cámara del teléfono abre la app con su sesión.
- **Mantener la cuenta activa:** casilla opcional al entrar; la sesión sigue hasta el fin del turno aunque se cierre la app.
- **Programar tarjetas desde la app de Android:** se escanea el QR impreso, se acerca la tarjeta y la app graba en el chip la misma dirección, la comprueba y registra el chip; desde ahí una copia no pasa.
- **Todas las pantallas en blanco:** el tablero del supervisor deja el tema oscuro; cifra principal sobre amarillo, gráficas en gris con lo importante en negro y llamados a la derecha.
- **Tablero cómodo en el celular:** menú para los enlaces, las tres partes lado a lado y barras con el nombre completo.
- **Secuencial con fecha:** se carga pegando las filas desde Excel (prefijo, lote, destino, versión y cantidad), con vista previa y errores por fila.
- **El modelo sale de la versión:** 4X4, HR16 y HR13 son Duster; LOGAN, KWID, SANDERO y STEPWAY, su modelo.
- **Una sola tarjeta de principio a fin, como la hoja:** se cuelga en base rodante y toma sola el siguiente carro del secuencial (nadie escoge); se retira en el stock y vuelve al mismo carro en la inspección de Pintura, donde se confirma el chasís.
- **Modo manual en base rodante:** se lee la tarjeta y se elige el carro, para reprocesos o carros fuera de orden.
- **Confirmación que se queda:** caja grande con tarjeta, cabina, lote, versión y destino hasta la siguiente lectura; destello de 2,5 s que se cierra al tocarlo.
- **Lista del día completa:** lo asignado no se borra; muestra la tarjeta, la hora, quién la asignó y si el carro ya salió de Soldadura.
- **Lector USB más firme:** un escaneo ya no se parte si la tableta está ocupada un instante.
- **Descripción opcional del defecto:** hasta 300 caracteres; la ven el recuperador, el inspector, MADC, garantía y la hoja en PDF.
- **Predicción por lote (sin IA):** para cada lote del día, qué les pasa a los carros iguales más que al resto de la planta, con una prueba estadística para no alarmar por casualidad.
- **«Carros como este suelen tener…»:** la misma pista en la pantalla del inspector y del operario.
- **Resumen del turno (sin IA):** planeados, asignados, certificados, defectos, tiempos, pendientes, llamados y tarjetas; para imprimir o copiar.
- Tarjeta reutilizable con QR y NFC en lugar de la hoja de papel.
- Reporte sin escribir: se toca la pieza y se elige el problema.
- Dos sellos digitales por defecto, con nombre y hora; quien recupera no valida.
- Vo. Bo. bloqueado mientras haya pendientes.
- Certificación con contraseña y liberación automática de la tarjeta.
- Tablero del supervisor en tres partes: conteos, trazabilidad y predicción.
- Búsqueda por VIN y hoja virtual en PDF para garantía; huella que detecta cambios después de la firma.
- Cinco idiomas (español, portugués, inglés, coreano y francés) y turno detectado solo.
- Funciona sin red y envía al volver, en orden y con su hora.
- Confirmación de 3 s para OK y NOK en el celular.
- Una cuenta por puesto de control final.
- Colores reales por modelo de Envigado.

## Infraestructura

- Dominio propio etiqueta.example.com.
- Servidor en Azure (Canadá Central) siempre encendido, sin depender del PC.
- Base PostgreSQL administrada en Azure.
- Aviso de versión nueva en la app de Android; la web se actualiza sola.

## Presupuesto

- Tarjeta con diseño: $2.500 (antes $4.500).
- Azure con precio de empresa: unos 3,1 MCOP al año (App Service B2 y PostgreSQL B2s en East US 2).
- Primer año: unos 9,1 MCOP (antes 10,9).
- Sin contratar personal: el sistema hace lo del contratista (hacer la hoja, decidir el carro, archivar); colgar la tarjeta es el mismo gesto de colgar la hoja.
- Prototipo: unos USD 13 al mes con el crédito de Azure for Students; alcanza de sobra hasta la final.

## Decisiones

- La tarjeta sigue el recorrido que confirmó la planta para la hoja: gancho en Soldadura, se retira en el stock, vuelve en la inspección de Pintura y viaja con la cabina.
- Sin tarjetas especiales para el gancho: se probó y se quitó por complicar algo simple.
- Secuencial con fecha y turno; el automático sigue el orden de la hoja.
- Mapa en vivo de la línea: no se hace.
- Sin IA en la predicción ni en el resumen: conteos y plantillas.

## Pruebas

- 158 pruebas de reglas (dominio).
- 73 pruebas de la API con PostgreSQL real, entre ellas un turno completo con el secuencial de la foto: 181 carros de base rodante a certificación.
- 25 pruebas de punta a punta en el navegador, en computador y celular.
