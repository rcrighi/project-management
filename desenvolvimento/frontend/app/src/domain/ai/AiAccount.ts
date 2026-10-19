import { DomainError } from '../shared/DomainError'
import { L, localized } from '../shared/Localization'

export type AiProvider = 'OpenAI' | 'Anthropic' | 'Gemini' | 'AzureOpenAI' | 'Mistral' | 'Groq' | 'DeepSeek' | 'Ollama' | 'LmStudio' | 'OpenAiCompatible'

export type AiAuthMode = 'ApiKey' | 'Subscription'

/** CLIs oficiais que permitem usar a assinatura do usuário (o Kronyx executa o CLI no servidor da API). */
export interface AiCliInfo {
  command: string
  product: string
  /** Comando (a partir da pasta `desenvolvimento`) que abre o login do CLI dentro do contêiner da API. */
  loginCommand: string
  setup: string[]
}

/** Situação do CLI no servidor da API. */
export interface AiCliStatus {
  provider: AiProvider
  command: string
  installed: boolean
  version: string | null
  loggedIn: boolean
  /** Conta conectada, quando o CLI informa (ex.: e-mail). */
  account: string | null
}

export type AiLoginState = 'Starting' | 'WaitingBrowser' | 'Verifying' | 'Completed' | 'Failed' | 'Cancelled'

/** Andamento do login de uma assinatura conduzido pela interface. */
export interface AiLoginStatus {
  id: string
  provider: AiProvider
  state: AiLoginState
  url: string | null
  /** Código do dispositivo (Codex): digitado na página aberta, sem colar nada de volta. */
  deviceCode: string | null
  /** O CLI aguarda o código mostrado após autorizar (Claude, Gemini). */
  needsCode: boolean
  message: string | null
}

export const isLoginFinished = (s: AiLoginStatus | null): boolean => !!s && ['Completed', 'Failed', 'Cancelled'].includes(s.state)

export interface AiProviderInfo {
  id: AiProvider
  label: string
  description: string
  local: boolean
  color: string
  /** Exige a chave de API (IAs locais normalmente não exigem). */
  needsKey: boolean
  /** O endereço é obrigatório (local ou recurso próprio); nos demais é opcional (proxy/gateway). */
  needsUrl: boolean
  urlPlaceholder: string
  modelPlaceholder: string
  /** Presente quando o provedor oferece uso por assinatura via CLI. */
  cli?: AiCliInfo
}

export const AI_PROVIDERS: AiProviderInfo[] = localized([
  { id: 'OpenAI', label: 'OpenAI', description: 'GPT-4o, o1 e demais modelos da OpenAI.', local: false, color: '#10a37f', needsKey: true, needsUrl: false, urlPlaceholder: 'https://api.openai.com (padrão)', modelPlaceholder: 'gpt-4o', cli: { command: 'codex', product: 'ChatGPT (Codex CLI)', loginCommand: 'scripts/ai-cli-login.sh codex', setup: ['O CLI já vem instalado na imagem da API.', 'Conecte a sua conta em "Ambiente de assinatura (CLI)", abaixo da lista de contas.'] } },
  { id: 'Anthropic', label: 'Claude (Anthropic)', description: 'Família de modelos Claude.', local: false, color: '#c96442', needsKey: true, needsUrl: false, urlPlaceholder: 'https://api.anthropic.com (padrão)', modelPlaceholder: 'claude-sonnet-5-5', cli: { command: 'claude', product: 'Claude Pro/Max (Claude Code)', loginCommand: 'scripts/ai-cli-login.sh claude', setup: ['O CLI já vem instalado na imagem da API.', 'Conecte a sua conta em "Ambiente de assinatura (CLI)", abaixo da lista de contas.'] } },
  { id: 'Gemini', label: 'Gemini (Google)', description: 'Modelos Gemini via Google AI Studio.', local: false, color: '#4285f4', needsKey: true, needsUrl: false, urlPlaceholder: 'https://generativelanguage.googleapis.com (padrão)', modelPlaceholder: 'gemini-2.0-flash', cli: { command: 'gemini', product: 'Google (Gemini CLI)', loginCommand: 'scripts/ai-cli-login.sh gemini', setup: ['O CLI já vem instalado na imagem da API.', 'Conecte a sua conta em "Ambiente de assinatura (CLI)", abaixo da lista de contas.'] } },
  { id: 'AzureOpenAI', label: 'Azure OpenAI', description: 'Modelos OpenAI hospedados no seu recurso Azure.', local: false, color: '#0078d4', needsKey: true, needsUrl: true, urlPlaceholder: 'https://meu-recurso.openai.azure.com', modelPlaceholder: 'nome-do-deployment' },
  { id: 'Mistral', label: 'Mistral AI', description: 'Modelos Mistral e Mixtral.', local: false, color: '#fa520f', needsKey: true, needsUrl: false, urlPlaceholder: 'https://api.mistral.ai (padrão)', modelPlaceholder: 'mistral-large-latest' },
  { id: 'Groq', label: 'Groq', description: 'Inferência rápida de modelos abertos.', local: false, color: '#f55036', needsKey: true, needsUrl: false, urlPlaceholder: 'https://api.groq.com/openai (padrão)', modelPlaceholder: 'llama-3.3-70b-versatile' },
  { id: 'DeepSeek', label: 'DeepSeek', description: 'Modelos DeepSeek Chat e Reasoner.', local: false, color: '#4d6bfe', needsKey: true, needsUrl: false, urlPlaceholder: 'https://api.deepseek.com (padrão)', modelPlaceholder: 'deepseek-chat' },
  { id: 'Ollama', label: 'Ollama', description: 'IA local rodando no Ollama.', local: true, color: '#3d3935', needsKey: false, needsUrl: true, urlPlaceholder: 'http://localhost:11434', modelPlaceholder: 'llama3.1' },
  { id: 'LmStudio', label: 'LM Studio', description: 'IA local servida pelo LM Studio.', local: true, color: '#6e3f75', needsKey: false, needsUrl: true, urlPlaceholder: 'http://localhost:1234', modelPlaceholder: 'nome-do-modelo' },
  { id: 'OpenAiCompatible', label: 'Outra IA local', description: 'Servidor compatível com a API da OpenAI (vLLM, LocalAI, llama.cpp…).', local: true, color: '#6f6962', needsKey: false, needsUrl: true, urlPlaceholder: 'http://servidor:8000', modelPlaceholder: 'nome-do-modelo' },
])

export const providerInfo = (id: AiProvider): AiProviderInfo => AI_PROVIDERS.find((p) => p.id === id)!

export interface AiAccount {
  id: string
  name: string
  provider: AiProvider
  authMode: AiAuthMode
  isLocal: boolean
  model: string | null
  baseUrl: string | null
  hasApiKey: boolean
  /** Final da chave cadastrada (a chave inteira nunca é devolvida). */
  apiKeyHint: string | null
  active: boolean
  isDefault: boolean
  updatedAt: string
}

export interface AiAccountInput {
  name: string
  provider: AiProvider
  model: string | null
  baseUrl: string | null
  /** Em branco numa edição mantém a chave atual. */
  apiKey: string | null
  active: boolean
  isDefault: boolean
  authMode: AiAuthMode
}

/** Modelos que a conta pode usar. `source`: consultado no provedor, sugerido pelo CLI (assinatura) ou plano B se a consulta falhou. */
export interface AiModels {
  models: string[]
  defaultModel: string | null
  source: 'provider' | 'cli' | 'fallback'
  message: string | null
}

export interface AiTestResult {
  ok: boolean
  message: string
  latencyMs: number
  models: string[]
}

export function validateAiAccount(input: AiAccountInput, editing: AiAccount | null): AiAccountInput {
  const info = providerInfo(input.provider)
  const name = input.name.trim()
  if (!name) throw new DomainError(L('O nome da conta é obrigatório.'))
  if (name.length > 100) throw new DomainError(L('O nome deve ter no máximo 100 caracteres.'))
  if (input.authMode === 'Subscription') {
    if (!info.cli) throw new DomainError(L('Este provedor não oferece uso por assinatura; use a chave de API.'))
    if (input.isDefault && !input.active) throw new DomainError(L('A conta padrão precisa estar ativa.'))
    return { ...input, name, baseUrl: null, apiKey: null, model: (input.model ?? '').trim() || null }
  }
  const baseUrl = (input.baseUrl ?? '').trim()
  if (info.needsUrl && !baseUrl) throw new DomainError(info.local ? L('Informe o endereço do servidor da IA local.') : L('Informe o endpoint do recurso.'))
  if (baseUrl && !/^https?:\/\/\S+$/i.test(baseUrl)) throw new DomainError(L('O endereço deve começar com http:// ou https://.'))
  const apiKey = (input.apiKey ?? '').trim()
  const keepsKey = editing && editing.provider === input.provider && editing.hasApiKey && editing.authMode === 'ApiKey'
  if (info.needsKey && !apiKey && !keepsKey) throw new DomainError(L('Informe a chave de API.'))
  if (input.isDefault && !input.active) throw new DomainError(L('A conta padrão precisa estar ativa.'))
  return { ...input, name, baseUrl: baseUrl || null, model: (input.model ?? '').trim() || null, apiKey: apiKey || null }
}
