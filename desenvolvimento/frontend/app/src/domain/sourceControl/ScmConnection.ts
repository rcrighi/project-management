import { DomainError } from '../shared/DomainError'
import { L, localized } from '../shared/Localization'

export type ScmProvider = 'GitHub' | 'GitLab' | 'Bitbucket' | 'AzureDevOps' | 'Gitea' | 'Other'

export interface ScmProviderInfo {
  id: ScmProvider
  label: string
  description: string
  color: string
  /** O endereço do servidor é obrigatório (servidores próprios); nos demais é opcional (versão corporativa). */
  needsUrl: boolean
  needsUsername: boolean
  needsOrganization: boolean
  urlPlaceholder: string
  organizationLabel: string
  organizationPlaceholder: string
  tokenLabel: string
  /** Onde o usuário gera o token e quais permissões conceder. */
  tokenHelp: string
}

export const SCM_PROVIDERS: ScmProviderInfo[] = localized([
  { id: 'GitHub', label: 'GitHub', description: 'GitHub.com ou GitHub Enterprise Server.', color: '#24292f', needsUrl: false, needsUsername: false, needsOrganization: false, urlPlaceholder: 'https://github.com (padrão) — ou https://github.suaempresa.com', organizationLabel: 'Organização', organizationPlaceholder: 'ex.: minha-empresa', tokenLabel: 'Token de acesso pessoal', tokenHelp: 'Em Settings → Developer settings → Personal access tokens, gere um token com acesso de leitura aos repositórios (Contents e Metadata).' },
  { id: 'GitLab', label: 'GitLab', description: 'GitLab.com ou GitLab auto-hospedado.', color: '#fc6d26', needsUrl: false, needsUsername: false, needsOrganization: false, urlPlaceholder: 'https://gitlab.com (padrão) — ou https://gitlab.suaempresa.com', organizationLabel: 'Grupo', organizationPlaceholder: 'ex.: minha-empresa/time', tokenLabel: 'Token de acesso pessoal', tokenHelp: 'Em Preferences → Access tokens, gere um token com os escopos read_api e read_repository.' },
  { id: 'Bitbucket', label: 'Bitbucket', description: 'Bitbucket Cloud.', color: '#0c66e4', needsUrl: false, needsUsername: true, needsOrganization: false, urlPlaceholder: 'https://api.bitbucket.org (padrão)', organizationLabel: 'Workspace', organizationPlaceholder: 'ex.: minha-empresa', tokenLabel: 'Senha de aplicativo', tokenHelp: 'Em Personal settings → App passwords, crie uma senha com permissão de leitura em Repositories e Account.' },
  { id: 'AzureDevOps', label: 'Azure DevOps', description: 'Azure Repos (dev.azure.com).', color: '#0078d4', needsUrl: false, needsUsername: false, needsOrganization: true, urlPlaceholder: 'https://dev.azure.com (padrão)', organizationLabel: 'Organização', organizationPlaceholder: 'ex.: minha-empresa', tokenLabel: 'Personal Access Token (PAT)', tokenHelp: 'Em User settings → Personal access tokens, gere um PAT com o escopo Code (Read) e Project and Team (Read).' },
  { id: 'Gitea', label: 'Gitea / Forgejo', description: 'Gitea, Forgejo ou Gogs na sua infraestrutura.', color: '#609926', needsUrl: true, needsUsername: false, needsOrganization: false, urlPlaceholder: 'https://git.suaempresa.com', organizationLabel: 'Organização', organizationPlaceholder: 'ex.: minha-empresa', tokenLabel: 'Token de acesso', tokenHelp: 'Em Settings → Applications, gere um token com permissão de leitura em repository e user.' },
  { id: 'Other', label: 'Outro servidor Git', description: 'Qualquer servidor Git com acesso por token.', color: '#6f6962', needsUrl: true, needsUsername: false, needsOrganization: false, urlPlaceholder: 'https://git.suaempresa.com', organizationLabel: 'Organização', organizationPlaceholder: 'opcional', tokenLabel: 'Token de acesso', tokenHelp: 'Use um token com permissão de leitura nos repositórios.' },
])

export const scmProviderInfo = (id: ScmProvider): ScmProviderInfo => SCM_PROVIDERS.find((p) => p.id === id)!

export interface ScmConnection {
  id: string
  name: string
  provider: ScmProvider
  baseUrl: string | null
  username: string | null
  organization: string | null
  hasToken: boolean
  /** Final do token cadastrado (o token inteiro nunca é devolvido). */
  tokenHint: string | null
  active: boolean
  updatedAt: string
}

export interface ScmConnectionInput {
  name: string
  provider: ScmProvider
  baseUrl: string | null
  username: string | null
  organization: string | null
  /** Em branco numa edição mantém o token atual. */
  token: string | null
  active: boolean
}

export interface ScmTestResult {
  ok: boolean
  message: string
  latencyMs: number
  account: string | null
}

export function validateScmConnection(input: ScmConnectionInput, editing: ScmConnection | null): ScmConnectionInput {
  const info = scmProviderInfo(input.provider)
  const name = (input.name ?? '').trim()
  if (!name) throw new DomainError(L('O nome da conexão é obrigatório.'))
  if (name.length > 100) throw new DomainError(L('O nome deve ter no máximo 100 caracteres.'))
  const baseUrl = (input.baseUrl ?? '').trim()
  if (info.needsUrl && !baseUrl) throw new DomainError(L('Informe o endereço do servidor.'))
  if (baseUrl && !/^https?:\/\/\S+$/i.test(baseUrl)) throw new DomainError(L('O endereço deve começar com http:// ou https://.'))
  const username = (input.username ?? '').trim()
  if (info.needsUsername && !username) throw new DomainError(L('Informe o usuário.'))
  const organization = (input.organization ?? '').trim()
  if (info.needsOrganization && !organization) throw new DomainError(L('Informe a organização do Azure DevOps.'))
  const token = (input.token ?? '').trim()
  const keepsToken = !!editing && editing.provider === input.provider && editing.hasToken
  if (!token && !keepsToken) throw new DomainError(L('Informe o token de acesso.'))
  return {
    ...input,
    name,
    baseUrl: baseUrl || null,
    username: info.needsUsername ? username : username || null,
    organization: organization || null,
    token: token || null,
  }
}
