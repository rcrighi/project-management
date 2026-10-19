import { localized } from '../shared/Localization'
export type ProjectType = 'Web' | 'Api' | 'Mobile' | 'Desktop' | 'Integration' | 'Other'
export type ProjectStatus = 'Planned' | 'InProgress' | 'Completed' | 'OnHold'

export const PROJECT_TYPE_LABELS: Record<ProjectType, string> = localized({
  Web: 'Sistema Web', Api: 'API', Mobile: 'Mobile', Desktop: 'Desktop', Integration: 'Integração', Other: 'Outro',
})

export const PROJECT_STATUS_LABELS: Record<ProjectStatus, string> = localized({
  Planned: 'Planejado', InProgress: 'Em andamento', Completed: 'Concluído', OnHold: 'Pausado',
})

export type RepositoryProvider = 'GitHub' | 'GitLab' | 'Bitbucket' | 'AzureDevOps' | 'Other'

export const REPOSITORY_PROVIDER_LABELS: Record<RepositoryProvider, string> = localized({
  GitHub: 'GitHub', GitLab: 'GitLab', Bitbucket: 'Bitbucket', AzureDevOps: 'Azure DevOps', Other: 'Git',
})

/** Repositório de código do projeto. */
export interface CodeRepository {
  name: string
  url: string
  /** Branch principal (opcional). */
  branch: string
}

export interface ProjectInput {
  name: string
  type: ProjectType
  version: string
  status: ProjectStatus
  groupId: string | null
  /** Valor esperado a ser gasto no projeto (orçamento). */
  plannedValue: number
  /** Valor de retorno do projeto (quanto ele economiza ou gera). */
  returnValue: number
  /** Repositórios de código do projeto. */
  repositories?: CodeRepository[]
}

export interface Project extends ProjectInput {
  id: string
  groupName: string | null
  createdAt: string
}

export interface ProjectGroup {
  id: string
  name: string
  parentId: string | null
}

export interface ProjectGroupNode extends ProjectGroup {
  children: ProjectGroupNode[]
}

export interface ProjectQuery {
  search: string
  groupId: string | null
  page: number
  pageSize: number
}

export interface Paged<T> {
  items: T[]
  total: number
  page: number
  pageSize: number
}

export const PAGE_SIZES = [10, 25, 50, 100]
