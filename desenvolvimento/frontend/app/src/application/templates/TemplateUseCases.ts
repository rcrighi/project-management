import type { Project } from '@/domain/projects/Project'
import { validateProject } from '@/domain/projects/ProjectRules'
import { DomainError } from '@/domain/shared/DomainError'
import type { CreateFromTemplateInput, ProjectTemplate, SaveTemplateInput } from '@/domain/templates/Template'
import type { TemplateRepository } from '@/domain/templates/TemplateRepository'
import { validateSaveTemplate } from '@/domain/templates/TemplateRules'
import { L } from '../../domain/shared/Localization'

export class ListTemplates {
  constructor(private readonly repository: TemplateRepository) {}
  execute(): Promise<ProjectTemplate[]> {
    return this.repository.list()
  }
}

export class SaveProjectAsTemplate {
  constructor(private readonly repository: TemplateRepository) {}
  execute(projectId: string, input: SaveTemplateInput): Promise<ProjectTemplate> {
    return this.repository.saveFromProject(projectId, validateSaveTemplate(input))
  }
}

export class DeleteTemplate {
  constructor(private readonly repository: TemplateRepository) {}
  execute(id: string): Promise<void> {
    return this.repository.remove(id)
  }
}

export class CreateProjectFromTemplate {
  constructor(private readonly repository: TemplateRepository) {}
  execute(templateId: string, input: CreateFromTemplateInput): Promise<Project> {
    if (!/^\d{4}-\d{2}-\d{2}$/.test(input.startDate)) throw new DomainError(L('Informe a data de início do projeto.'))
    return this.repository.createProject(templateId, { project: validateProject(input.project), startDate: input.startDate })
  }
}
