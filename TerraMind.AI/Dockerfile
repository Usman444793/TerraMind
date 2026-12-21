FROM python:3.12-slim

WORKDIR /app

RUN apt-get update && apt-get install -y --no-install-recommends libgomp1 curl \
    && rm -rf /var/lib/apt/lists/*

COPY requirements.txt .
RUN pip install --no-cache-dir -r requirements.txt

COPY . .

# Train & serialize production models if artifacts were not pre-mounted
RUN if [ ! -f artifacts/crop_model.joblib ]; then python -m ml.train_pipeline; fi

RUN useradd -m -u 10001 terramind && chown -R terramind:terramind /app
USER terramind

ENV PORT=8001
EXPOSE 8001

HEALTHCHECK --interval=30s --timeout=5s --start-period=25s --retries=3 \
  CMD sh -c "curl -fsS http://localhost:${PORT:-8001}/health" || exit 1

CMD ["sh", "-c", "uvicorn app.main:app --host 0.0.0.0 --port ${PORT:-8001} --workers 1"]
