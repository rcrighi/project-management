import type { Paged, Project, ProjectGroup, ProjectInput, ProjectQuery } from '@/domain/projects/Project'
import type { ProjectRepository } from '@/domain/projects/ProjectRepository'
import type { HttpClient } from '../http/HttpClient'

export class HttpProjectRepository implements ProjectRepository {
  constructor(private readonly http: HttpClient) {}

  list(query: ProjectQuery): Promise<Paged<Project>> {
    const params = new URLSearchParams({ page: String(query.page), pageSize: String(query.pageSize) })
    if (query.search) params.set('search', query.search)
    if (query.groupId) params.set('groupId', query.groupId)
    return this.http.request('GET', `/api/projects?${params}`)
  }

  create(input: ProjectInput): Promise<Project> {
    return this.http.request('POST', '/api/projects', input)
  }

  update(id: string, input: ProjectInput): Promise<Project> {
    return this.http.request('PUT', `/api/projects/${id}`, input)
  }

  duplicate(id: string, name: string | null, shiftDays: number): Promise<Project> {
    return this.http.request('POST', `/api/projects/${id}/duplicate`, { name, shiftDays })
  }

  move(id: string, groupId: string | null): Promise<Project> {
    return this.http.request('PUT', `/api/projects/${id}/group`, { groupId })
  }

  async remove(id: string): Promise<void> {
    await this.http.request('DELETE', `/api/projects/${id}`)
  }

  listGroups(): Promise<ProjectGroup[]> {
    return this.http.request('GET', '/api/project-groups')
  }

  async removeGroup(id: string): Promise<void> {
    await this.http.request('DELETE', `/api/project-groups/${id}`)
  }

  createGroup(name: string, parentId: string | null): Promise<ProjectGroup> {
    return this.http.request('POST', '/api/project-groups', { name, parentId })
  }
}
