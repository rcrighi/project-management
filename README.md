<div align="center">

# Kronyx

**Gestão de projetos que enxerga o prazo, o custo e o risco antes de o problema chegar.**

Cronograma com caminho crítico, board Kanban, custos e ROI, alertas de atraso e um assistente de IA que conhece o seu projeto, tudo em uma só plataforma, no seu servidor.

![.NET 10](https://img.shields.io/badge/.NET-10-512BD4?logo=dotnet&logoColor=white)
![Vue 3](https://img.shields.io/badge/Vue-3-4FC08D?logo=vuedotjs&logoColor=white)
![PostgreSQL 17](https://img.shields.io/badge/PostgreSQL-17-4169E1?logo=postgresql&logoColor=white)
![Docker](https://img.shields.io/badge/Docker-compose-2496ED?logo=docker&logoColor=white)

</div>

![Painel executivo do portfólio](documentos/screenshots/02-home.png)

---

## Por que o Kronyx

Planilhas e ferramentas genéricas mostram o que *foi planejado*. O Kronyx responde às perguntas que a diretoria e o gerente de projeto realmente fazem:

- **Vamos entregar no prazo?** A previsão é recalculada pelo ritmo real de execução, em dias úteis, contra a baseline.
- **Estamos dentro do orçamento?** O custo estimado vem de recursos × duração mais Capex/Opex, e é comparado ao valor planejado e ao retorno esperado (ROI).
- **O que está atrasando?** Impactos registrados nas tarefas (escopo, dependência, cliente, técnico…) viram a *causa dos atrasos* no painel.
- **O que fazer agora?** Um assistente de IA cruza cronograma, diário, impactos e código dos repositórios para sugerir ações.

## Funcionalidades

| Área | O que entrega |
|---|---|
| **Painel executivo** | Visão consolidada do portfólio: saúde dos projetos, tarefas atrasadas/em risco, próxima entrega, causas de atraso. |
| **Dashboard do projeto** | Progresso real × planejado, IDP, previsão de término, custo e retorno do investimento, leitura automática em linguagem natural. |
| **Cronograma (Gantt e calendário)** | WBS hierárquico, dependências FS/SS/FF/SF com defasagem, cálculo em dias úteis, **caminho crítico**, folga, **baseline** e comparação de prazo. |
| **Board Kanban** | Colunas configuráveis com limite de WIP, filtros por responsável e item pai; sincronizado com o cronograma. |
| **Recursos e custos** | Cadastro de recursos com custo/hora, nivelamento de recursos, despesas **Capex/Opex**, fixas/variáveis, recorrentes, previstas/realizadas. |
| **Impactos e histórico** | Registro de impactos com severidade e dias de atraso; trilha de auditoria completa por tarefa e por projeto. |
| **Colaboração** | Comentários tipados (diário, checkpoint, decisão, risco, aprendizado), menções `@` e notificações. |
| **Alertas e notificações** | Alertas de prazo, lembretes de atualização de tarefas, envio por e-mail (SMTP), grupos de notificação e regras por projeto. |
| **Integração com repositórios** | Conexão com GitHub, GitLab, Bitbucket, Azure DevOps e Gitea: atividade de commits e vulnerabilidades por projeto. |
| **Assistente de IA** | Criar e revisar cronograma, analisar atrasos, sugerir melhorias e ações corretivas. Suporta OpenAI, Anthropic, Gemini, Azure OpenAI, Mistral, Groq, DeepSeek, Ollama, LM Studio e endpoints compatíveis, por **chave de API ou assinatura via CLI**. Segredos são redigidos antes de irem ao modelo. |
| **Segurança e acesso** | Login local ou SSO (Active Directory, Microsoft Entra ID, federação SAML), JWT, senhas com PBKDF2, chaves de IA criptografadas (AES). |

## Screenshots

### Dashboard do projeto
Progresso, previsão de término, custo × retorno e leitura automática do estado do projeto.

![Dashboard do projeto](documentos/screenshots/04-dashboard.png)

### Cronograma com Gantt, dependências e baseline
![Cronograma](documentos/screenshots/06-cronograma.png)

### Board
![Board Kanban](documentos/screenshots/05-board.png)

### Custos do projeto (Capex/Opex)
![Custos](documentos/screenshots/08-custos.png)

<details>
<summary>Mais telas</summary>

**Login**

![Login](documentos/screenshots/01-login.png)

**Projetos e grupos**

![Projetos](documentos/screenshots/03-projetos.png)

**Recursos**

![Recursos](documentos/screenshots/07-recursos.png)

</details>

> Os dados dos prints são fictícios, gerados para demonstração.

---

## Arquitetura

Backend e frontend seguem **DDD / Clean Architecture**, com dependências apontando sempre para o domínio.

```mermaid
flowchart LR
    U[Usuário] --> W[Web · Vue 3 + nginx]
    W -- /api --> A[API · ASP.NET Core .NET 10]
    A --> D[(PostgreSQL 17)]
    A --> S[SMTP]
    A --> G[GitHub · GitLab · Bitbucket · Azure DevOps]
    A --> L[Provedores de IA / CLIs]
```

| Camada | Backend (`desenvolvimento/backend`) | Frontend (`desenvolvimento/frontend/app`) |
|---|---|---|
| Domínio | `Kronyx.Domain`: entidades, regras e interfaces de repositório | `src/domain` |
| Aplicação | `Kronyx.Application`: casos de uso, DTOs | `src/application` |
| Infraestrutura | `Kronyx.Infrastructure`: EF Core + PostgreSQL, JWT, SMTP, IA | `src/infrastructure`: HTTP, DI |
| Apresentação | `Kronyx.Api`: controllers, workers (notificações e lembretes) | `src/presentation`: views, componentes, composables |

**Stack:** C# / .NET 10 · EF Core · PostgreSQL 17 · Vue 3 · TypeScript · Vite · Mermaid · Docker Compose · xUnit (backend) · Vitest (frontend).

### Documentação técnica

Em [documentos/Tecnicos](documentos/Tecnicos) há 12 documentos em PDF:

| # | Documento |
|---|---|
| 01 | [Visão geral do sistema](documentos/Tecnicos/01-Visao-Geral-do-Sistema.pdf) |
| 02 | [Arquitetura do backend](documentos/Tecnicos/02-Arquitetura-do-Backend.pdf) |
| 03 | [Arquitetura do frontend](documentos/Tecnicos/03-Arquitetura-do-Frontend.pdf) |
| 04 | [Modelo de dados](documentos/Tecnicos/04-Modelo-de-Dados.pdf) |
| 05 | [Referência da API REST](documentos/Tecnicos/05-Referencia-da-API-REST.pdf) |
| 06 | [Segurança e autenticação](documentos/Tecnicos/06-Seguranca-e-Autenticacao.pdf) |
| 07 | [Regras de negócio](documentos/Tecnicos/07-Regras-de-Negocio.pdf) |
| 08 | [Integração com IA](documentos/Tecnicos/08-Integracao-com-IA.pdf) |
| 09 | [Integração com repositórios](documentos/Tecnicos/09-Integracao-com-Repositorios.pdf) |
| 10 | [Notificações e alertas](documentos/Tecnicos/10-Notificacoes-e-Alertas.pdf) |
| 11 | [Infraestrutura e implantação](documentos/Tecnicos/11-Infraestrutura-e-Implantacao.pdf) |
| 12 | [Testes e guia de desenvolvimento](documentos/Tecnicos/12-Testes-e-Guia-de-Desenvolvimento.pdf) |

---

## Como subir o projeto

### Pré-requisitos

- [Docker](https://www.docker.com/) com Docker Compose (caminho recomendado)
- Para rodar sem Docker: [.NET SDK 10](https://dotnet.microsoft.com/), [Node.js 22+](https://nodejs.org/) e um PostgreSQL 17

### Opção 1: ambiente completo com Docker

```bash
cd desenvolvimento
docker compose up --build
```

| Serviço | URL |
|---|---|
| Aplicação web | http://localhost:5173 |
| API | http://localhost:8080 (health check em `/health`) |

Acesse a aplicação com o usuário de desenvolvimento criado na primeira execução:

| Login | Senha |
|---|---|
| `admin` | `admin123` |

As migrações do banco rodam automaticamente na inicialização (`Database__MigrateOnStartup`).

> ⚠️ **Antes de ir para produção**, defina `JWT_KEY`, `ADMIN_LOGIN` e `ADMIN_PASSWORD` por variáveis de ambiente (ou arquivo `.env`) e troque as credenciais do banco no `docker-compose.yml`. Os valores padrão existem só para desenvolvimento.

Variáveis aceitas pelo `docker compose`:

| Variável | Padrão | Uso |
|---|---|---|
| `WEB_PORT` | `5173` | Porta do frontend |
| `JWT_KEY` | chave de desenvolvimento | Chave de assinatura dos tokens JWT |
| `ADMIN_LOGIN` / `ADMIN_PASSWORD` | `admin` / `admin123` | Administrador criado no primeiro start |

Comandos úteis:

```bash
docker compose down            # para os containers (mantém os dados)
docker compose down -v         # para e apaga também o banco
docker compose up --build      # reconstrói e sobe novamente
```

### Opção 2: desenvolvimento sem Docker

Suba um PostgreSQL e rode a API e o frontend em terminais separados.

```bash
# API: http://localhost:8080
cd desenvolvimento/backend/src/Kronyx.Api
dotnet run

# Frontend: dev server com proxy /api -> http://localhost:8080
cd desenvolvimento/frontend/app
npm install
npm run dev
```

A connection string padrão (em `appsettings.json`) aponta para `localhost:5432`, banco, usuário e senha `kronyx`; sobrescreva com a variável `ConnectionStrings__Default`. Para criar o administrador inicial e aplicar as migrações, defina `Auth__SeedAdmin=true` e `Database__MigrateOnStartup=true`.

### Testes

Os testes rodam de forma autônoma, sem banco e sem a API no ar.

```bash
# Backend
cd desenvolvimento/backend
docker compose run --rm --build tests          # ou: dotnet test

# Frontend
cd desenvolvimento/frontend
docker compose run --rm --build tests
```

Para gerar o relatório em Markdown e outras formas de execução, veja [desenvolvimento/execute.md](desenvolvimento/execute.md).

### Ativando o assistente de IA

1. Em **IA**, cadastre uma conta de IA escolhendo o provedor e o modo de autenticação.
2. **Chave de API**: informe a chave (armazenada criptografada).
3. **Assinatura (CLI)**: use o script para autenticar o CLI dentro do container da API; o login fica em um volume e sobrevive a rebuilds.

```bash
cd desenvolvimento
scripts/ai-cli-login.sh claude    # Claude Pro/Max
scripts/ai-cli-login.sh codex     # ChatGPT
scripts/ai-cli-login.sh gemini    # Conta Google
scripts/ai-cli-login.sh status    # versão dos CLIs instalados
```

---

## Estrutura do repositório

```
desenvolvimento/
├── backend/            API .NET 10 (Domain, Application, Infrastructure, Api) + testes
├── frontend/           app Vue 3 (app/) + testes Vitest (tests/)
├── scripts/            utilitários (login dos CLIs de IA)
├── docker-compose.yml  ambiente completo: banco + API + web
└── execute.md          guia de execução e testes
documentos/
├── Tecnicos/           documentação técnica (PDF)
├── screenshots/        imagens usadas neste README
└── layout/             material de layout
```

---

## Roadmap

> Proposta de direção do produto. Itens e ordem podem mudar conforme o uso e o feedback.

**Entregue**
- [x] Portfólio, projetos, grupos e clientes
- [x] Cronograma com dependências, caminho crítico e baseline
- [x] Board Kanban configurável com limite de WIP
- [x] Recursos, nivelamento e custos Capex/Opex com ROI
- [x] Impactos, comentários, menções e trilha de auditoria
- [x] Alertas de prazo e notificações por e-mail
- [x] Integração com repositórios e vulnerabilidades
- [x] Assistente de IA multiprovedor (chave de API e assinatura via CLI)
- [x] Login local e SSO (AD, Entra ID, SAML)

**Próximos passos**
- [ ] Papéis e permissões por projeto (visualizador, editor, gerente)
- [ ] Multi-idioma (hoje a interface é em português) e multi-moeda
- [ ] Importação e exportação de cronogramas (MS Project, Excel/CSV) e relatórios em PDF
- [ ] API pública documentada (OpenAPI/Swagger) e webhooks
- [ ] Integrações de notificação com Slack e Microsoft Teams

**Em avaliação**
- [ ] Gestão de riscos com matriz de probabilidade × impacto
- [ ] Apontamento de horas (timesheet) e custo realizado por hora lançada
- [ ] Simulação de cenários (*what-if*) no cronograma e no orçamento
- [ ] Aplicativo móvel / PWA para acompanhamento
- [ ] Pipeline de CI/CD, publicação de imagens e guia de implantação em Kubernetes

---

## Contribuindo

1. Crie uma branch a partir de `master`.
2. Rode os testes do backend e do frontend antes de abrir o pull request.
3. Siga a organização em camadas: o domínio não depende de nenhuma outra camada.

## Licença

Defina a licença do projeto antes da distribuição pública. Até lá, todos os direitos reservados.
