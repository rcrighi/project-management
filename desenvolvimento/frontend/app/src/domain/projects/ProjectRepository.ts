import type { Paged, Project, ProjectGroup, ProjectInput, ProjectQuery } from './Project'

export interface ProjectRepository {
  list(query: ProjectQuery): Promise<Paged<Project>>
  create(input: ProjectInput): Promise<Project>
  update(id: string, input: ProjectInput): Promise<Project>
  /** Copia o projeto (cadastro, recursos, board e cronograma), deslocando as datas em `shiftDays` dias corridos. */
  duplicate(id: string, name: string | null, shiftDays: number): Promise<Project>
  move(id: string, groupId: string | null): Promise<Project>
  remove(id: string): Promise<void>
  listGroups(): Promise<ProjectGroup[]>
  createGroup(name: string, parentId: string | null): Promise<ProjectGroup>
  removeGroup(id: string): Promise<void>
}
