FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY Kronyx.sln ./
COPY src/Kronyx.Domain/*.csproj src/Kronyx.Domain/
COPY src/Kronyx.Application/*.csproj src/Kronyx.Application/
COPY src/Kronyx.Infrastructure/*.csproj src/Kronyx.Infrastructure/
COPY src/Kronyx.Api/*.csproj src/Kronyx.Api/
COPY tests/Kronyx.Tests/*.csproj tests/Kronyx.Tests/
RUN dotnet restore
COPY . .
RUN dotnet publish src/Kronyx.Api -c Release -o /app --no-restore

# CLIs oficiais das IAs, usados no modo "assinatura" das contas de IA (Configurações > Inteligência Artificial).
FROM node:22-slim AS ai-clis
RUN npm install -g @anthropic-ai/claude-code @openai/codex @google/gemini-cli && npm cache clean --force

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
COPY --from=ai-clis /usr/local/lib/node_modules /usr/local/lib/node_modules
COPY --from=ai-clis /usr/local/bin /usr/local/bin
# O login de cada CLI fica em /home/app (volume persistente "ai-cli-home" no compose); os CLIs não se atualizam sozinhos.
ENV HOME=/home/app DISABLE_AUTOUPDATER=1
COPY --from=build /app .
# Pasta dos anexos das tarefas (volume persistente "attachments" no compose); precisa ser do usuário não-root da API.
RUN mkdir -p /data/attachments && chown $APP_UID /data/attachments
ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080
USER $APP_UID
ENTRYPOINT ["dotnet", "Kronyx.Api.dll"]
