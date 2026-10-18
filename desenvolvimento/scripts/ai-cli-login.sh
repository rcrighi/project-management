#!/usr/bin/env bash
# Faz o login dos CLIs de IA dentro do contêiner da API (modo "assinatura" das contas de IA).
# O login fica no volume "ai-cli-home" e sobrevive a rebuilds. Execute a partir da pasta "desenvolvimento".
#
#   scripts/ai-cli-login.sh claude    # Claude Pro/Max  (dentro do claude: /login)
#   scripts/ai-cli-login.sh codex     # ChatGPT         (codex login --device-auth)
#   scripts/ai-cli-login.sh gemini    # Conta Google    (abre o gemini; escolha o login com Google)
#   scripts/ai-cli-login.sh status    # versão de cada CLI instalado
#   scripts/ai-cli-login.sh logout <claude|codex|gemini>   # apaga o login guardado
set -euo pipefail
cd "$(dirname "$0")/.."

run() { docker compose exec -it "$@"; }

case "${1:-}" in
  claude) echo "Dentro do Claude Code digite /login, abra o link, autorize e cole o código. Depois /exit."; run api claude ;;
  codex)  run api codex login --device-auth ;;
  gemini) echo "Escolha 'Login with Google'. NO_BROWSER=true faz o CLI mostrar o link em vez de abrir o navegador."; run -e NO_BROWSER=true api gemini ;;
  status) for c in claude codex gemini; do printf '%-7s ' "$c"; docker compose exec -T api "$c" --version 2>&1 | head -1; done ;;
  logout)
    case "${2:-}" in
      claude) docker compose exec -T api sh -c 'rm -rf ~/.claude ~/.claude.json' ;;
      codex)  docker compose exec -T api sh -c 'rm -rf ~/.codex' ;;
      gemini) docker compose exec -T api sh -c 'rm -rf ~/.gemini' ;;
      *) echo "Uso: $0 logout <claude|codex|gemini>"; exit 1 ;;
    esac
    echo "Login de $2 removido." ;;
  *) echo "Uso: $0 <claude|codex|gemini|status|logout>"; exit 1 ;;
esac
