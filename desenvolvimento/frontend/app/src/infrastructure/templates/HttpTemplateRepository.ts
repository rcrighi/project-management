import type { Project } from '@/domain/projects/Project'
import type { CreateFromTemplateInput, ProjectTemplate, SaveTemplateInput } from '@/domain/templates/Template'
import type { TemplateRepository } from '@/domain/templates/TemplateRepository'
import type { HttpClient } from '../http/HttpClient'

export class HttpTemplateRepository implements TemplateRepository {
  constructor(private readonly http: HttpClient) {}

  list(): Promise<ProjectTemplate[]> {
    return this.http.request('GET', '/api/project-templates')
  }

  saveFromProject(projectId: string, input: SaveTemplateInput): Promise<ProjectTemplate> {
    return this.http.request('POST', `/api/projects/${projectId}/template`, input)
  }

  async remove(id: string): Promise<void> {
    await this.http.request('DELETE', `/api/project-templates/${id}`)
  }

  createProject(templateId: string, input: CreateFromTemplateInput): Promise<Project> {
    return this.http.request('POST', `/api/project-templates/${templateId}/projects`, { project: input.project, startDate: input.startDate })
  }
}
