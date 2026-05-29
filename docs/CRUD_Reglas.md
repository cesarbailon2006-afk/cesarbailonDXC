# CRUD de Reglas de Validacion

Resumen de lo que cambio en la pagina /Reglas y como funciona por dentro.

## Pre-requisito: ejecutar el script de auditoria

Antes de usar el CRUD nuevo hay que crear la tabla de auditoria en Azure SQL:

```sql
-- Ejecutar en Azure SQL (ventana SSMS, Azure Data Studio, portal o sqlcmd)
-- Archivo: SQL/CreateReglasAuditoria.sql
```

La tabla es `ReglasAuditoria`. Si no existe, la app sigue arrancando y los cambios funcionan, pero se pierde el historial (y la pestana Auditoria queda vacia).

## Funcionalidades nuevas

| Feature                | Donde                                   |
|------------------------|-----------------------------------------|
| Crear regla            | Boton "Nueva regla" en cada pestana     |
| Eliminar regla         | Boton papelera en cada fila             |
| Duplicar regla         | Boton `bi-files` (la copia queda desactivada) |
| Reordenar              | Arrastra por la columna del grip        |
| Buscar / filtrar       | Barra superior (codigo, campo, descripcion, severidad, estado) |
| Severidad y parametros para **ReglasComentario** | Antes solo se podia activar/desactivar |
| Pestana Auditoria      | Ultimos 50 eventos con JSON antes/despues |

## Comportamiento

### Crear

El modal pre-rellena los valores por defecto razonables. El dropdown de `TipoValidacion` lista solo los tipos conocidos en `TipoReglaMetadata`. Si el tipo no acepta parametros, los que envies se ignoran en el servidor (defensa doble).

Los codigos deben ser unicos en tu criterio, pero la BD no tiene UNIQUE constraint - si creas dos con el mismo codigo, el sistema los acepta. Considera ponerle UNIQUE si te interesa enforcement.

### Eliminar

Pide confirmacion JS. Elimina fisicamente (no soft-delete) y registra un evento `ELIMINAR` en auditoria con el JSON completo de la regla antes de borrarla. Si en el futuro quieres recuperarla, puedes leerla del campo `ValoresAntes`.

### Duplicar

Crea una copia con el sufijo `-COPY` en el codigo, prefijo `[Copia]` en la descripcion, y `Activa=0`. La copia se crea desactivada para que revises antes de activarla. Queda en la pestana correspondiente con un `-COPY` (o `-COPY2`, `-COPY3`, ...) al final del codigo.

### Reordenar

Drag-and-drop con [SortableJS](https://github.com/SortableJS/Sortable). Al soltar una fila, se manda un POST con JSON a `ReordenarGenerales` / `ReordenarCategorias` / `ReordenarComentarios`. El backend actualiza el campo `Orden` dentro de una transaccion.

Las reglas bloqueadas (por `CodigosBloqueados` o `SoloLectura`) no permiten arrastre: el grip aparece en gris.

### Buscar / filtrar

Client-side, sin AJAX. Filtra por `data-search`, `data-severidad` y `data-activa` en las filas. Afecta a las tres pestanas simultaneamente.

## Auditoria

Cada accion de escritura (toggle, severidad, parametros, crear, eliminar, duplicar, reordenar) escribe una fila en `ReglasAuditoria`:

- `TablaRegla`: GENERAL | CATEGORIA | COMENTARIO
- `IdReglaOrigen`: id al que apunta (NULL en ELIMINAR y REORDENAR)
- `Accion`: TOGGLE | SEVERIDAD | PARAMETROS | CREAR | ELIMINAR | DUPLICAR | REORDENAR
- `ValoresAntes` / `ValoresDespues`: snapshot JSON del registro

La pestana "Auditoria" y el dashboard Home muestran los ultimos eventos, ordenados por fecha descendente.

## Codigos bloqueados

Sigue funcionando igual que antes:

- `TipoReglaMetadata.SoloLectura` por tipo
- `TipoReglaMetadata.CodigosBloqueados` (HashSet) por codigo especifico

Una regla bloqueada no se puede toggle, cambiar severidad, editar parametros ni eliminar desde la UI. Se muestra con candado y sin botones.

## Seguridad

Todos los endpoints:
- Requieren `[Autenticado]` (sesion de Azure AD + ManagerID en session).
- Tienen `[ValidateAntiForgeryToken]` (se manda en el form o en el header `RequestVerificationToken` para endpoints JSON).
- La severidad se valida contra `SeveridadesValidas` antes de escribir.
- Los parametros se normalizan segun la metadata del tipo (si el tipo no usa un parametro, se fuerza a NULL aunque venga texto).
