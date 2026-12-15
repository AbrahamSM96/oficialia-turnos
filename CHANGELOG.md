# Novedades de Oficialía de Partes

Cambios de cada versión, escritos para las personas que usan el sistema. El texto de cada
versión aparece en GitHub y dentro del programa ("Novedades") después de actualizarse.

**Antes de crear un tag `vX.Y.Z`, agrega arriba su sección `## [X.Y.Z] - AAAA-MM-DD`**:
la publicación falla si no existe. Usa solo estas secciones: `Nuevo`, `Mejorado`,
`Corregido`, `Diseño`, y escribe cada punto en **una sola línea** (el programa no une
líneas partidas). Guía completa: `docs/releasing.md`.

## [0.9.1] - 2026-12-15

### Mejorado
- Prueba de las actualizaciones automáticas: si estás leyendo esto dentro del programa, se actualizó solo.

## [0.9.0] - 2026-12-15

Versión piloto: se usa junto con el Access mientras se confirma que todo funciona.

### Nuevo
- Primera versión del sistema que reemplaza la base de datos de Access: varias personas pueden trabajar al mismo tiempo sin que se ponga lento.
- Registro de oficios con turno y folio automáticos, sin números repetidos.
- Turnar un oficio a una o varias áreas, con su instrucción.
- Adjuntar el oficio escaneado y el acuse en PDF, y abrirlos desde el programa.
- Volante de turno: vista previa, impresión y guardado en PDF.
- Búsqueda de oficios por folio, remitente, asunto o número de oficio, con filtros por fecha, área, sector, municipio, prioridad y estado.
- Inicio con los oficios recibidos hoy, este mes y este año, y gráficas por área, sector y mes.
- Administración de catálogos y de usuarios (solo administradores).
- Historial de 2026 migrado desde Access.
- El programa se actualiza solo cuando hay una versión nueva.

### Diseño
- Imagen institucional con modo claro y modo oscuro.
