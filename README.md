# Etiqueta de garantía de calidad digital

Sistema de trazabilidad digital para la etiqueta de garantía de calidad en una línea de ensamble automotriz, mediante tarjetas reutilizables con código QR y chip NFC.

Trabajo de grado presentado para optar al título de Ingeniero de Datos y Software.

| | |
|---|---|
| **Autores** | Juan Carlos Álvarez Arias, Luisa María Giraldo Berrío, Eva María Espitia Velásquez |
| **Asesor** | Andrés Felipe Hernández Marulanda |
| **Programa** | Ingeniería de Datos y Software, Facultad de Ingenierías |
| **Institución** | Universidad de San Buenaventura, Medellín, Colombia |
| **Año** | 2026 |

El informe final está en [`documentos/informe-final`](documentos/informe-final), en PDF, en Word y en LaTeX.

## Problema

En una planta de ensamble, cada vehículo lleva una hoja de papel donde se anotan los defectos que se encuentran, los sellos de quien los recupera y de quien los valida, los vistos buenos de cada etapa y la firma final. Esa hoja se digitaliza al día siguiente, así que la información de calidad llega tarde para reaccionar durante el turno. Además, nada impide dar un visto bueno con un defecto abierto, y para consultar la historia de un vehículo hay que encontrar la hoja en el archivo.

## Solución

La hoja se reemplaza por una tarjeta reutilizable que solo lleva un número (T-0000) en el código QR y en el chip NFC. La historia completa del vehículo vive en el sistema, y cada evento se registra en el puesto donde ocurre:

- **Registro sin escribir:** se toca la pieza en el dibujo de la carrocería y se elige el problema de una lista.
- **Dos sellos por defecto:** el del recuperador y el del inspector, con nombre y hora. Quien recupera no puede validar.
- **Visto bueno condicionado:** ninguna base da su visto bueno mientras tenga defectos abiertos.
- **Certificación con contraseña:** exige los 14 vistos buenos y cero pendientes, y libera la tarjeta para el siguiente vehículo.
- **Integridad verificable:** al certificar se calcula una huella SHA-256 de la hoja; si después alguien altera un registro, la consulta de garantía lo detecta.
- **Operación sin conexión:** las acciones se guardan en el dispositivo y se envían en orden cuando vuelve la red, sin duplicados.
- **Tiempo real:** cada cambio llega a todas las pantallas en menos de un segundo.
- **Tablero de supervisión:** conteos del turno frente a lo normal, defectos repetidos, cierres en lote y alertas que usan la distribución de Poisson para no alarmar por casualidad.
- **Consulta de garantía:** búsqueda por VIN, cabina u orden, con la línea de tiempo y la hoja virtual imprimible.
- **Cinco idiomas:** español, inglés, portugués, francés y coreano.

![Proceso actual frente al propuesto](documentos/figuras/f1_proceso.png)

## Arquitectura

![Arquitectura del sistema](documentos/figuras/f2_arquitectura.png)

| Capa | Tecnología |
|---|---|
| Servidor | C# con .NET 10, ASP.NET Core (API mínima), SignalR |
| Datos | PostgreSQL 17, Entity Framework Core 10 con Npgsql |
| Identidad | ASP.NET Core Identity (PBKDF2, bloqueo por intentos, sesiones por turno) |
| Cliente web | React 19, TypeScript, Vite, Tailwind CSS 4, TanStack Query, i18next |
| Sin conexión | IndexedDB (Dexie) y service worker (Workbox) |
| Móvil | Capacitor 8 para Android, con NFC y lector de códigos nativos |
| Contrato | OpenAPI con tipos generados para el cliente |
| Nube | Azure App Service (Linux) y Azure Database for PostgreSQL Flexible Server |

El dominio no depende de ninguna biblioteca externa: el vehículo es la raíz del agregado y garantiza las reglas de la hoja, lo que permite probarlas sin base de datos.

![Modelo de dominio](documentos/figuras/f5_dominio.png)

## Estructura del repositorio

```
├── src/
│   ├── Etiqueta.Dominio/          Entidades, reglas de la hoja, turnos, huella de integridad y cálculos del tablero
│   ├── Etiqueta.Infraestructura/  Base de datos, migraciones, identidad, sesiones y auditoría
│   ├── Etiqueta.Api/              Servicios HTTP por módulo y canal de tiempo real
│   └── Etiqueta.Sembrador/        Datos sintéticos: historia de 60 días, secuencial del día y usuarios de prueba
├── pruebas/
│   ├── Etiqueta.Dominio.Pruebas/  Pruebas unitarias de las reglas y los cálculos
│   └── Etiqueta.Api.Pruebas/      Pruebas de integración contra PostgreSQL en contenedor
├── web/                           Aplicación React (pantallas por rol), pruebas de punta a punta y proyecto Android
├── infra/                         Guiones de creación de recursos y publicación en Azure
└── documentos/
    ├── informe-final/             Informe del trabajo de grado (PDF, Word y fuentes LaTeX)
    ├── figuras/                   Diagramas del informe
    ├── bitacora-de-avances.md     Registro de funciones y decisiones durante el desarrollo
    └── cuentas-y-ciclos.html      Roles, sellos y ciclo de vida del defecto, explicados con ejemplos
```

## Ejecución local

Requisitos: .NET SDK 10, Node.js 22 y Docker.

```bash
docker compose up -d                                    # PostgreSQL 17 local
dotnet run --project src/Etiqueta.Sembrador             # migra la base y crea 60 días de datos sintéticos
dotnet run --project src/Etiqueta.Api                   # API en http://localhost:5080
cd web && npm ci && npm run dev                         # aplicación en http://localhost:5173
```

El sembrador genera los usuarios de prueba de cada rol y escribe sus credenciales en `documentos/usuarios-prueba.md`, que no se versiona.

## Pruebas y resultados

```bash
dotnet test                       # dominio e integración (la integración necesita Docker)
cd web && npx playwright test     # punta a punta, con la API y la web corriendo
```

| Conjunto | Pruebas | Resultado |
|---|---|---|
| Dominio (xUnit) | 160 | 160 correctas |
| API e integración (xUnit y Testcontainers) | 79 | 79 correctas |
| Punta a punta (Playwright) | 25 | 25 correctas |

| Medición | Resultado |
|---|---|
| Carga contra el servidor en Azure | 600 de 600 peticiones correctas a 32 por segundo |
| Capacidad de lectura (1 núcleo) | 420 a 600 lecturas por segundo sin errores; la planta necesita unas 12 |
| Tiempo real con 60 pantallas | la última pantalla al día en unos 350 ms |
| Búsqueda de garantía | cerca de 10 ms |

## Datos y confidencialidad

Todos los datos del repositorio son sintéticos, calibrados con un secuencial real de 181 vehículos y con la mezcla de modelos publicada de la planta. El repositorio no contiene contraseñas ni cadenas de conexión de producción; en Azure, la API entra a la base con la identidad administrada del App Service.

## Licencia

Trabajo académico. Su uso queda sujeto a las políticas de propiedad intelectual de la Universidad de San Buenaventura.
