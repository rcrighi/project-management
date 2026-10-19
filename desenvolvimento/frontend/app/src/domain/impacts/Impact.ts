import { DomainError } from '../shared/DomainError'
import { L, LF, localized } from '../shared/Localization'

export type ImpactCategory =
  | 'Scope' | 'Dependency' | 'Resources' | 'Technical' | 'ClientApproval' | 'Requirements' | 'Estimation' | 'External' | 'Other'
export type ImpactSeverity = 'Low' | 'Medium' | 'High'

/** Impacto registrado numa atividade: o motivo de um atraso (ou do risco de atraso). */
export interface TaskImpact {
  id: string
  taskId: string
  category: ImpactCategory
  /** Motivo personalizado do projeto; quando presente, é exibido no lugar da categoria. */
  reason?: string | null
  severity: ImpactSeverity
  description: string
  delayDays: number
  resolved: boolean
  createdAt: string
  resolvedAt: string | null
  createdBy: string
}

export interface ImpactInput {
  category: ImpactCategory
  reason?: string | null
  severity: ImpactSeverity
  description: string
  delayDays: number
}

export const MAX_IMPACT_DESCRIPTION = 1000
export const MAX_IMPACT_DELAY_DAYS = 3650
export const MAX_IMPACT_REASON = 60

/** Motivo cadastrado no projeto, oferecido além dos motivos padrão. */
export interface ImpactReason {
  id: string
  name: string
}

export const IMPACT_CATEGORY_LABELS: Record<ImpactCategory, string> = localized({
  Scope: 'Mudança de escopo',
  Dependency: 'Dependência / predecessora',
  Resources: 'Falta de recurso ou equipe',
  Technical: 'Problema técnico',
  ClientApproval: 'Aprovação ou retorno do cliente',
  Requirements: 'Requisitos incompletos',
  Estimation: 'Estimativa subestimada',
  External: 'Fornecedor ou fator externo',
  Other: 'Outro',
})

/** Texto do motivo de um impacto: o personalizado, se houver, senão o nome da categoria. */
export const impactReasonLabel = (i: { category: ImpactCategory; reason?: string | null }): string => i.reason || IMPACT_CATEGORY_LABELS[i.category]

export function validateImpactReason(name: string): string {
  const text = (name ?? '').trim()
  if (!text) throw new DomainError(L('Informe o nome do motivo.'))
  if (text.length > MAX_IMPACT_REASON) throw new DomainError(LF('O motivo deve ter no máximo {MAX_IMPACT_REASON} caracteres.', { MAX_IMPACT_REASON }))
  return text
}

export const IMPACT_SEVERITY_LABELS: Record<ImpactSeverity, string> = localized({ Low: 'Baixa', Medium: 'Média', High: 'Alta' })
export const IMPACT_SEVERITY_COLORS: Record<ImpactSeverity, string> = { Low: '#2e9e6b', Medium: '#e8a013', High: '#c9302c' }
export const IMPACT_CATEGORIES = Object.keys(IMPACT_CATEGORY_LABELS) as ImpactCategory[]
export const IMPACT_SEVERITIES = Object.keys(IMPACT_SEVERITY_LABELS) as ImpactSeverity[]

export function validateImpact(input: ImpactInput): ImpactInput {
  const description = (input.description ?? '').trim()
  if (!description) throw new DomainError('Descreva o impacto.')
  if (description.length > MAX_IMPACT_DESCRIPTION) throw new DomainError(LF('A descrição deve ter no máximo {MAX_IMPACT_DESCRIPTION} caracteres.', { MAX_IMPACT_DESCRIPTION }))
  if (!Number.isInteger(input.delayDays) || input.delayDays < 0 || input.delayDays > MAX_IMPACT_DELAY_DAYS) {
    throw new DomainError(LF('Os dias de atraso devem ser um número inteiro entre 0 e {MAX_IMPACT_DELAY_DAYS}.', { MAX_IMPACT_DELAY_DAYS }))
  }
  return { ...input, description }
}

export const openImpacts = (impacts: TaskImpact[] | undefined): TaskImpact[] => (impacts ?? []).filter((i) => !i.resolved)

/** A mais grave entre as severidades informadas (nula se não houver). */
export function topSeverity(impacts: TaskImpact[]): ImpactSeverity | null {
  const order: ImpactSeverity[] = ['High', 'Medium', 'Low']
  return order.find((s) => impacts.some((i) => i.severity === s)) ?? null
}
