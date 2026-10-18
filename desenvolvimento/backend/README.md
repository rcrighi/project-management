# Kronyx Backend

API .NET 10 (C#) com DDD / Clean Architecture.

```
src/Kronyx.Domain          Entidades, regras de negócio, interfaces de repositório
src/Kronyx.Application     Casos de uso (serviços), DTOs
src/Kronyx.Infrastructure  EF Core + PostgreSQL, repositórios
src/Kronyx.Api             Controllers, tratamento de erros, composição
tests/Kronyx.Tests         Testes de domínio, aplicação e integração da API (autônomo)
```

Dependências: Api → Application/Infrastructure → Domain.

## Rodar a API (Docker)
    docker compose up --build        # http://localhost:8080/api/customers  |  /health

## Rodar os testes (Docker, autônomo, sem banco)
    docker compose run --rm --build tests

## Sem Docker
    dotnet test
