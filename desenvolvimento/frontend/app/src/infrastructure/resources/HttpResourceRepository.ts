import type { ProjectCost, Resource, ResourceInput } from '@/domain/resources/Resource'
import type { ResourceRepository } from '@/domain/resources/ResourceRepository'
import type { HttpClient } from '../http/HttpClient'

export class HttpResourceRepository implements ResourceRepository {
  constructor(private readonly http: HttpClient) {}

  private base = (projectId: string) => `/api/projects/${projectId}/resources`

  list(projectId: string): Promise<Resource[]> {
    return this.http.request('GET', this.base(projectId))
  }

  create(projectId: string, input: ResourceInput): Promise<Resource> {
    return this.http.request('POST', this.base(projectId), input)
  }

  update(projectId: string, id: string, input: ResourceInput): Promise<Resource> {
    return this.http.request('PUT', `${this.base(projectId)}/${id}`, input)
  }

  async remove(projectId: string, id: string): Promise<void> {
    await this.http.request('DELETE', `${this.base(projectId)}/${id}`)
  }

  projectCost(projectId: string): Promise<ProjectCost> {
    return this.http.request('GET', `/api/projects/${projectId}/cost`)
  }
}
