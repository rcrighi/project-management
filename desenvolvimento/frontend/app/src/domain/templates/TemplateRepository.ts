import type { Project } from '../projects/Project'
import type { CreateFromTemplateInput, ProjectTemplate, SaveTemplateInput } from './Template'

export interface TemplateRepository {
  list(): Promise<ProjectTemplate[]>
  saveFromProject(projectId: string, input: SaveTemplateInput): Promise<ProjectTemplate>
  remove(id: string): Promise<void>
  createProject(templateId: string, input: CreateFromTemplateInput): Promise<Project>
}
