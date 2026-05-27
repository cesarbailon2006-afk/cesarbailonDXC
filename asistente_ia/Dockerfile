# Microservicio Asistente IA — multi-stage build
# Stage 1: dependencias (incluye descarga del modelo de embeddings)
FROM python:3.11-slim AS builder
WORKDIR /build
ENV PIP_NO_CACHE_DIR=1
COPY requirements.txt .
RUN pip install --user -r requirements.txt

# Pre-descargar el modelo de embeddings para que la imagen ya lo lleve dentro.
# Asi el primer arranque en produccion no necesita internet.
RUN python -c "from sentence_transformers import SentenceTransformer; \
    SentenceTransformer('paraphrase-multilingual-MiniLM-L12-v2')"

# Stage 2: runtime ligero
FROM python:3.11-slim
WORKDIR /app
ENV PYTHONUNBUFFERED=1 \
    PYTHONDONTWRITEBYTECODE=1 \
    PATH=/root/.local/bin:$PATH

# Copiamos las dependencias instaladas y la cache de modelos del stage anterior
COPY --from=builder /root/.local /root/.local
COPY --from=builder /root/.cache /root/.cache

COPY app/   ./app/
COPY data/  ./data/
COPY train/ ./train/

EXPOSE 8000
HEALTHCHECK --interval=30s --timeout=5s --retries=3 \
  CMD python -c "import urllib.request,sys; \
    sys.exit(0 if urllib.request.urlopen('http://localhost:8000/health').status==200 else 1)"

CMD ["uvicorn", "app.main:app", "--host", "0.0.0.0", "--port", "8000"]
