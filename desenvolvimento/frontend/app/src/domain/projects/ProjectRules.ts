import { DomainError } from '../shared/DomainError'
import type { CodeRepository, Project, ProjectGroup, ProjectGroupNode, ProjectInput, RepositoryProvider } from './Project'
import { PROJECT_STATUS_LABELS, PROJECT_TYPE_LABELS } from './Project'
import { L, LF } from '../shared/Localization'

export const MAX_PROJECT_VALUE = 1_000_000_000

const hostOf = (url: string): string => {
  try { return new URL(url).hostname.toLowerCase() } catch { /* formato scp: usuario@host:caminho */ }
  const m = /^[^@\s]+@([^:\s]+):/.exec(url)
  return m ? m[1].toLowerCase() : ''
}

export function isValidRepositoryUrl(url: string): boolean {
  if (!url || /\s/.test(url)) return false
  try {
    const u = new URL(url)
    return ['http:', 'https:', 'ssh:', 'git:'].includes(u.protocol) && !!u.hostname
  } catch { /* tenta o formato scp */ }
  return /^[^@\s]+@[^:\s]+:[^\s]+$/.test(url)
}

export function repositoryProvider(url: string): RepositoryProvider {
  const host = hostOf(url)
  if (host.includes('github')) return 'GitHub'
  if (host.includes('gitlab')) return 'GitLab'
  if (host.includes('bitbucket')) return 'Bitbucket'
  if (host.includes('dev.azure.com') || host.includes('visualstudio.com')) return 'AzureDevOps'
  return 'Other'
}

const repositoryKey = (url: string) => url.replace(/\/+$/, '').replace(/\.git$/i, '').toLowerCase()

/** Normaliza um repositório; sem nome, usa o último trecho do endereço. */
export function validateRepository(input: CodeRepository): CodeRepository {
  const url = (input.url ?? '').trim()
  if (!url) throw new DomainError(L('O endereço do repositório é obrigatório.'))
  if (url.length > 500) throw new DomainError(L('O endereço do repositório deve ter no máximo 500 caracteres.'))
  if (!isValidRepositoryUrl(url)) throw new DomainError(L('Endereço inválido. Use http(s)://, ssh:// ou git@host:caminho.'))
  const name = (input.name ?? '').trim() || (url.replace(/\/+$/, '').split(/[/:]/).pop() ?? '').replace(/\.git$/i, '') || L('repositório')
  if (name.length > 100) throw new DomainError(L('O nome do repositório deve ter no máximo 100 caracteres.'))
  const branch = (input.branch ?? '').trim()
  if (branch.length > 100) throw new DomainError(L('A branch deve ter no máximo 100 caracteres.'))
  return { name, url, branch }
}

export function validateRepositories(list: CodeRepository[]): CodeRepository[] {
  const result = list.map(validateRepository)
  const seen = new Set<string>()
  for (const r of result) {
    const key = repositoryKey(r.url)
    if (seen.has(key)) throw new DomainError(LF('O repositório "{url}" foi informado mais de uma vez.', { url: r.url }))
    seen.add(key)
  }
  return result
}

export function validateProject(input: ProjectInput): ProjectInput {
  const name = (input.name ?? '').trim()
  if (!name) throw new DomainError(L('O nome do projeto é obrigatório.'))
  if (name.length > 200) throw new DomainError(L('O nome do projeto deve ter no máximo 200 caracteres.'))
  const version = (input.version ?? '').trim()
  if (version.length > 50) throw new DomainError(L('A versão deve ter no máximo 50 caracteres.'))
  const plannedValue = input.plannedValue ?? 0
  const returnValue = input.returnValue ?? 0
  if (!Number.isFinite(plannedValue) || plannedValue < 0 || plannedValue > MAX_PROJECT_VALUE) throw new DomainError(L('Informe um valor planejado entre 0 e 1.000.000.000.'))
  if (!Number.isFinite(returnValue) || returnValue < 0 || returnValue > MAX_PROJECT_VALUE) throw new DomainError(L('Informe um valor de retorno entre 0 e 1.000.000.000.'))
  const repositories = input.repositories ? validateRepositories(input.repositories) : undefined
  return { ...input, repositories, name, version, plannedValue: Math.round(plannedValue * 100) / 100, returnValue: Math.round(returnValue * 100) / 100 }
}

export function validateGroupName(name: string): string {
  const trimmed = (name ?? '').trim()
  if (!trimmed) throw new DomainError(L('O nome do grupo é obrigatório.'))
  if (trimmed.length > 100) throw new DomainError(L('O nome do grupo deve ter no máximo 100 caracteres.'))
  return trimmed
}

/** Transforma a lista plana de grupos em árvore (raízes primeiro; irmãos em ordem alfabética). */
export function buildGroupTree(groups: ProjectGroup[]): ProjectGroupNode[] {
  const nodes = new Map<string, ProjectGroupNode>(groups.map((g) => [g.id, { ...g, children: [] }]))
  const roots: ProjectGroupNode[] = []
  for (const node of nodes.values()) {
    const parent = node.parentId ? nodes.get(node.parentId) : undefined
    ;(parent ? parent.children : roots).push(node)
  }
  const sort = (list: ProjectGroupNode[]) => {
    list.sort((a, b) => a.name.localeCompare(b.name, 'pt-BR'))
    list.forEach((n) => sort(n.children))
  }
  sort(roots)
  return roots
}

/** Lista os grupos com o caminho completo ("Pai / Filho") para escolher o grupo superior. */
export function groupOptions(groups: ProjectGroup[]): { id: string; label: string }[] {
  const byId = new Map(groups.map((g) => [g.id, g]))
  const label = (g: ProjectGroup): string => (g.parentId && byId.has(g.parentId) ? `${label(byId.get(g.parentId)!)} / ${g.name}` : g.name)
  return groups.map((g) => ({ id: g.id, label: label(g) })).sort((a, b) => a.label.localeCompare(b.label, 'pt-BR'))
}

const csvCell = (value: string) => (/[";\n\r]/.test(value) ? `"${value.replace(/"/g, '""')}"` : value)

/** CSV com separador ";" (padrão do Excel em pt-BR). */
export function projectsToCsv(projects: Project[]): string {
  const header = ['#', 'Nome', 'Grupo', 'Tipo', L('Versão'), L('Situação')]
  const rows = projects.map((p, i) => [
    String(i + 1), p.name, p.groupName ?? '', PROJECT_TYPE_LABELS[p.type], p.version, PROJECT_STATUS_LABELS[p.status],
  ])
  return [header, ...rows].map((r) => r.map(csvCell).join(';')).join('\r\n')
}
