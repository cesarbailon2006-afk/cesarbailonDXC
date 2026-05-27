# Asistente IA — Validador de Solicitudes

Microservicio local que convierte los errores opacos del validador en
sugerencias accionables ("¿quisiste decir 'Colas Larrayagad, Victor'? [Aplicar]").

**Sin LLM, sin tokens, sin internet** después de la primera descarga del modelo
de embeddings.

## Arquitectura en 30 segundos

Tres capas en cascada. Cada error pasa por la siguiente solo si la anterior no
estuvo lo bastante segura.

| Capa | Técnica | Cubre | Coste |
|------|---------|-------|-------|
| 1. Fuzzy matching | `rapidfuzz` sobre cada catálogo | Typos, mayúsculas, espacios | 0, ms |
| 2. Embeddings semánticos | `sentence-transformers` local | Parecido en significado | 0, segundos |
| 3. Clasificador | `scikit-learn` entrenado con histórico | Combinaciones inválidas | 0, requiere datos |

## Estructura

```
asistente_ia/
├── app/                    Código del servicio
│   ├── main.py             FastAPI
│   ├── schemas.py          Contratos JSON
│   ├── config.py           Configuración
│   ├── core/
│   │   ├── fuzzy.py        Capa 1
│   │   ├── semantica.py    Capa 2
│   │   ├── clasificador.py Capa 3
│   │   └── orquestador.py  Pega las 3 capas
│   └── data/loader.py      Carga catálogos
├── data/                   CSV de catálogos (sustituir por los reales)
├── models/                 Embeddings precalculados (se generan solos)
├── train/                  Scripts de entrenamiento
├── sql/                    DDL para MySQL
├── csharp/                 Cliente para Project_DXC
├── tests/
├── Dockerfile
├── docker-compose.yml
└── requirements.txt
```

## Levantar en local

```bash
# Opción A: con Docker (recomendado en producción)
docker compose up --build

# Opción B: directamente con uvicorn (desarrollo)
pip install -r requirements.txt
uvicorn app.main:app --reload --port 8000
```

Comprobar que está vivo:
```bash
curl http://localhost:8000/health
```

## Probar una sugerencia

```bash
curl -X POST http://localhost:8000/sugerencia \
  -H "Content-Type: application/json" \
  -d '{
    "solicitudId": 1,
    "campo": "Manager",
    "valorActual": "Colas Larrayad, Victor",
    "reglaViolada": "REG_MANAGER_NO_VALIDO",
    "contextoFila": {}
  }'
```

Respuesta esperada:
```json
{
  "diagnostico": "El valor 'Colas Larrayad, Victor' del campo 'Manager' no cumple la regla REG_MANAGER_NO_VALIDO.",
  "explicacion": "El valor introducido se parece a 'Colas Larrayagad, Victor' con un 95% de similitud...",
  "sugerencia": {
    "campo": "Manager",
    "valorPropuesto": "Colas Larrayagad, Victor",
    "confianza": 0.953,
    "metodo": "fuzzy"
  },
  "alternativas": [...],
  "fuentes": ["regla:REG_MANAGER_NO_VALIDO", "catalogo:managers"],
  "procesadoMs": 12
}
```

## Cuando lleguen los CSV reales

1. Sustituir los CSV de `data/` por los exportados de MySQL Workbench.
   Mantener los mismos nombres de fichero y columnas (`NombreManager`,
   `NombreEmpresa`, `NombreSubtipo`, `Descripcion` para códigos de pago).
2. Borrar los embeddings cacheados:
   ```bash
   rm models/emb_*.npy
   ```
3. Reiniciar el contenedor:
   ```bash
   docker compose restart
   ```
   La primera petición tras el reinicio recalculará los embeddings de los
   nuevos catálogos (segundos). Lo siguientes ya van directos.

## Cuando haya histórico de correcciones

Hay que ejecutar primero los SQL de `sql/`:
```sql
SOURCE sql/01_solicitudesauditoria.sql;
SOURCE sql/02_sugerencias_feedback.sql;
```

Luego cada vez que un manager corrige un error, se inserta una fila en
`solicitudesauditoria`. Cuando haya volumen suficiente (>200 correcciones por
campo), entrenar el clasificador:

```bash
# 1) Exportar de MySQL a CSV
mysql -u root -p validador_solicitud_db \
  -e "SELECT ... FROM solicitudesauditoria ..." \
  > data/solicitudes_corregidas.csv

# 2) Entrenar
python train/entrenar_clasificador.py
```

Se generarán `models/clf_manager.pkl`, `models/clf_subtipo.pkl`, etc.
Recargar sin reiniciar:
```bash
curl -X POST http://localhost:8000/reentrenar
```

## Integración con el backend C# (Project_DXC)

En la carpeta `csharp/` están listos para copiar:

| Fichero | Destino en Project_DXC |
|---------|------------------------|
| `SugerenciaIA.cs` | `Models/SugerenciaIA.cs` |
| `AsistenteValidacionService.cs` | `Services/AsistenteValidacionService.cs` |
| `appsettings.partial.json` | Fusionar con el `appsettings.json` existente |

En `Program.cs`:
```csharp
builder.Services.AddMemoryCache();
builder.Services.AddHttpClient<IAsistenteValidacionService, AsistenteValidacionService>();
```

En `SolicitudesPendientesController.cs`, tras obtener los errores del
`Validador_solicitud`, llamar al asistente y poblar la sugerencia.

## Tests

```bash
pytest tests/ -v
```

## Métricas para vigilar (desde el día 1)

La vista `vw_tasa_aceptacion_ia` (creada por `02_sugerencias_feedback.sql`)
muestra el % de sugerencias que el manager acepta. Objetivo: > 70% a los 3
meses.

## Roadmap

- [x] Capa 1 — fuzzy
- [x] Capa 2 — embeddings
- [x] Capa 3 — esqueleto del clasificador
- [ ] Capa 3 — entrenar con datos reales (cuando lleguen)
- [ ] Endpoint `/explicar/{idRegla}` con detalle de la regla
- [ ] Métricas Prometheus
