# Kronyx Frontend

Vue 3 + TypeScript + Vite, organizado em camadas DDD (`app/src`):

```
domain/          Entidades, value objects, interfaces de repositório (sem dependências)
application/     Casos de uso
infrastructure/  HTTP client, repositórios concretos, container de DI
presentation/    Views, componentes, composables, router
```

Dependências: presentation → application → domain ← infrastructure.

- `app/`   aplicação
- `tests/` projeto de testes independente (Vitest)

    docker compose up --build                      # app em http://localhost:5173
    docker compose run --rm --build tests          # testes
