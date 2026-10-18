# Execução do projeto

Todos os comandos partem da pasta `desenvolvimento`.

## 1. Fechar todos os processos do backend e dos testes

Para a API, o banco e remove os containers e a rede (o volume do banco `pgdata` é mantido):

```bash
cd backend
docker compose --profile tests down --remove-orphans
```

Para apagar também os dados do banco, acrescente `-v`:

```bash
docker compose --profile tests down --remove-orphans -v
```

Se estiver rodando **sem Docker** (`dotnet run` / `dotnet test`), encerre os processos .NET:

```bash
pkill -f Kronyx.Api
pkill -f "dotnet.*Kronyx.Tests"
```

Conferir que não restou nada:

```bash
docker compose ps
pgrep -fl Kronyx
```

## 2. Executar o frontend

Com Docker (http://localhost:5173):

```bash
cd frontend
docker compose up --build
```

Sem Docker (dev server com proxy `/api` → `http://localhost:8080`):

```bash
cd frontend/app
npm install
npm run dev
```

Testes do frontend (projeto separado, autônomo): `cd frontend && docker compose run --rm --build tests`

## 3. Executar os testes

Com Docker (autônomo, não precisa de banco nem da API no ar):

```bash
cd backend
docker compose run --rm --build tests
```

Sem Docker:

```bash
cd backend
dotnet test
```

## 4. Executar os testes e gerar o relatório em Markdown

Gera `desenvolvimento/test-result/test-backend.md` (a pasta é criada automaticamente):

```bash
cd backend
DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=1 dotnet test \
  --results-directory ../test-result \
  --logger "liquid.md;LogFileName=test-backend.md;Title=Resultado dos testes - Backend"
```

> `DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=1` evita que o relatório mostre a taxa de sucesso como `1000%` em sistemas em português.

Pelo Docker (o relatório é gerado dentro do container e copiado para `desenvolvimento/test-result/test-backend.md`):

```bash
cd backend
mkdir -p ../test-result
docker rm -f kronyx-tests 2>/dev/null
docker compose run --build --name kronyx-tests tests
docker cp kronyx-tests:/test-result/test-backend.md ../test-result/test-backend.md
docker rm kronyx-tests
```

> Não é usado volume (`-v`) porque o Docker Desktop não monta pastas deste HD externo.

## Extra: subir o backend

```bash
cd backend
docker compose up --build        # API em http://localhost:8080  |  health: /health
```
