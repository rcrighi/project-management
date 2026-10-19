import { DomainError } from '../shared/DomainError'
import { L, LF, localized } from '../shared/Localization'

/** Tipos de alteração do projeto sobre os quais um grupo de signatários pode ser notificado. */
export type NotificationCategory = 'Project' | 'Schedule' | 'Tasks' | 'Impacts' | 'Comments' | 'Resources' | 'Financial'

export interface CategoryInfo {
  id: NotificationCategory
  label: string
  description: string
  example: string
  color: string
  icon: string[]
}

export const CATEGORIES: CategoryInfo[] = localized([
  {
    id: 'Schedule', label: 'Cronograma', color: '#0e7490',
    description: 'Estrutura e prazos: tarefas criadas, excluídas ou movidas; mudanças de datas, durações e predecessoras.',
    example: 'Término da tarefa #12 mudou de 20/10 para 24/10.',
    icon: ['M3 5h8', 'M7 12h10', 'M13 19h8', 'M3 3v18'],
  },
  {
    id: 'Tasks', label: 'Tarefas', color: '#3f5fae',
    description: 'Edição de uma tarefa: nome, estado, % concluído, responsáveis e anotações.',
    example: '"Integrar gateway": % concluído 40 → 60.',
    icon: ['M9 11l3 3 8-8', 'M21 12v7a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2V5a2 2 0 0 1 2-2h11'],
  },
  {
    id: 'Impacts', label: 'Impactos e atrasos', color: '#e05a2b',
    description: 'Impactos (motivos de atraso) registrados, alterados, resolvidos ou removidos.',
    example: 'Impacto registrado: aprovação do cliente · +5 dias.',
    icon: ['M12 3 2 21h20L12 3z', 'M12 10v5', 'M12 18h.01'],
  },
  {
    id: 'Comments', label: 'Diário', color: '#b8860b',
    description: 'Novos registros e comentários feitos no diário das tarefas.',
    example: 'Registro no diário de "Homologação": reunião com o cliente.',
    icon: ['M21 15a2 2 0 0 1-2 2H8l-5 4V5a2 2 0 0 1 2-2h14a2 2 0 0 1 2 2z'],
  },
  {
    id: 'Financial', label: 'Financeiro', color: '#1f8f5f',
    description: 'Custos (Capex/Opex), valor planejado, valor de retorno e valor por hora dos recursos.',
    example: 'Novo custo cadastrado: servidor · R$ 5.000,00.',
    icon: ['M12 1v22', 'M17 5H9.5a3.5 3.5 0 0 0 0 7h5a3.5 3.5 0 0 1 0 7H6'],
  },
  {
    id: 'Resources', label: 'Recursos', color: '#7b4a86',
    description: 'Novos recursos do projeto, mudança de função ou de valor por hora, e exclusões.',
    example: 'Recurso alterado: Ana · valor/hora R$ 100 → R$ 120.',
    icon: ['M12 2 2 7l10 5 10-5-10-5z', 'm2 17 10 5 10-5', 'm2 12 10 5 10-5'],
  },
  {
    id: 'Project', label: 'Cadastro do projeto', color: '#6e3f75',
    description: 'Dados do projeto: nome, tipo, versão, situação e grupo.',
    example: 'Situação: Planejado → Em andamento.',
    icon: ['M20 20a2 2 0 0 0 2-2V8a2 2 0 0 0-2-2h-7.9a2 2 0 0 1-1.69-.9L9.6 3.9A2 2 0 0 0 7.93 3H4a2 2 0 0 0-2 2v13a2 2 0 0 0 2 2Z'],
  },
])

export const ALL_CATEGORIES: NotificationCategory[] = CATEGORIES.map((c) => c.id)
export const categoryInfo = (id: NotificationCategory): CategoryInfo => CATEGORIES.find((c) => c.id === id)!

export interface Recipient { name: string; email: string }

export interface NotificationGroup {
  id: string
  name: string
  description: string
  active: boolean
  categories: NotificationCategory[]
  members: Recipient[]
  createdAt: string
}

export interface NotificationGroupInput {
  name: string
  description: string
  active: boolean
  categories: NotificationCategory[]
  members: Recipient[]
}

export interface NotificationGroupsData { groups: NotificationGroup[]; emailEnabled: boolean }

export interface NotificationLogEntry {
  id: string
  at: string
  category: NotificationCategory
  title: string
  groups: string
  recipients: number
  sent: number
  failed: number
  error: string
  isTest: boolean
}

export interface GroupTestResult { sent: boolean; recipients: number; delivered: number; failed: number; message: string }

export const MAX_MEMBERS = 50

/** Modelos para criar grupos comuns rapidamente. */
export interface GroupTemplate { id: string; label: string; description: string; categories: NotificationCategory[] }
export const GROUP_TEMPLATES: GroupTemplate[] = localized([
  { id: 'management', label: 'Gestão', description: 'Acompanha tudo o que muda no projeto.', categories: ALL_CATEGORIES },
  { id: 'team', label: 'Equipe técnica', description: 'Cronograma, tarefas, impactos e diário.', categories: ['Schedule', 'Tasks', 'Impacts', 'Comments'] },
  { id: 'finance', label: 'Financeiro', description: 'Custos, valores e recursos.', categories: ['Financial', 'Resources'] },
  { id: 'sponsor', label: 'Patrocinador / cliente', description: 'Prazos, impactos e dados do projeto.', categories: ['Project', 'Schedule', 'Impacts'] },
])

const EMAIL = /^[^\s@]+@[^\s@]+\.[^\s@]+$/
export const isEmail = (v: string) => EMAIL.test(v.trim())

/**
 * Lê signatários colados em texto: "ana@x.com, Bia <bia@y.com>; carlos@z.com" (vírgula, ponto e vírgula ou quebra de linha).
 * Devolve os válidos (sem repetir) e os trechos que não são e-mails.
 */
export function parseRecipients(text: string, existing: Recipient[] = []): { added: Recipient[]; invalid: string[] } {
  const seen = new Set(existing.map((m) => m.email.toLowerCase()))
  const added: Recipient[] = []
  const invalid: string[] = []
  for (const raw of text.split(/[,;\n]+/).map((p) => p.trim()).filter(Boolean)) {
    const m = /^(.*?)<\s*([^<>]+?)\s*>$/.exec(raw)
    const email = (m ? m[2] : raw).trim().toLowerCase()
    const name = m ? m[1].trim().replace(/^"|"$/g, '') : ''
    if (!isEmail(email)) { invalid.push(raw); continue }
    if (seen.has(email)) continue
    seen.add(email)
    added.push({ name, email })
  }
  return { added, invalid }
}

/** Valida e normaliza o grupo antes de enviá-lo à API. */
export function validateGroup(input: NotificationGroupInput): NotificationGroupInput {
  const name = input.name.trim()
  if (!name) throw new DomainError(L('O nome do grupo é obrigatório.'))
  if (name.length > 80) throw new DomainError(L('O nome do grupo deve ter no máximo 80 caracteres.'))
  const description = input.description.trim()
  if (description.length > 200) throw new DomainError(L('A descrição deve ter no máximo 200 caracteres.'))
  if (input.categories.length === 0) throw new DomainError(L('Escolha ao menos um tipo de notificação para o grupo.'))
  if (input.members.length > MAX_MEMBERS) throw new DomainError(LF('Um grupo pode ter no máximo {MAX_MEMBERS} signatários.', { MAX_MEMBERS }))
  for (const m of input.members) if (!isEmail(m.email)) throw new DomainError(LF('E-mail inválido: "{email}".', { email: m.email }))
  const order = ALL_CATEGORIES
  return {
    name, description, active: input.active,
    categories: [...new Set(input.categories)].sort((a, b) => order.indexOf(a) - order.indexOf(b)),
    members: input.members.map((m) => ({ name: m.name.trim(), email: m.email.trim().toLowerCase() })),
  }
}

/** Quantos grupos ativos recebem cada tipo (para destacar o que ninguém recebe). */
export function coverage(groups: NotificationGroup[]): Record<NotificationCategory, number> {
  const result = Object.fromEntries(ALL_CATEGORIES.map((c) => [c, 0])) as Record<NotificationCategory, number>
  for (const g of groups) if (g.active && g.members.length > 0) for (const c of g.categories) result[c]++
  return result
}

export const initials = (text: string) => text.split(/[\s@._-]+/).filter(Boolean).slice(0, 2).map((w) => w[0]!.toUpperCase()).join('') || '?'
