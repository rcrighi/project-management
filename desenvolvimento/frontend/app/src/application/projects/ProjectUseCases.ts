import type { Paged, Project, ProjectGroup, ProjectInput, ProjectQuery } from '@/domain/projects/Project'
import type { ProjectRepository } from '@/domain/projects/ProjectRepository'
import { DomainError } from '@/domain/shared/DomainError'
import { validateShiftDays } from '@/domain/shared/DateShift'
import { validateGroupName, validateProject } from '@/domain/projects/ProjectRules'
import { L } from '../../domain/shared/Localization'

export class ListProjects {
  constructor(private readonly repository: ProjectRepository) {}
  execute(query: ProjectQuery): Promise<Paged<Project>> {
    return this.repository.list({ ...query, search: query.search.trim() })
  }
}

/** Cria o projeto quando `id` é nulo; caso contrário atualiza. */
export class SaveProject {
  constructor(private readonly repository: ProjectRepository) {}
  async execute(id: string | null, input: ProjectInput): Promise<Project> {
    const valid = validateProject(input)
    return id === null ? this.repository.create(valid) : this.repository.update(id, valid)
  }
}

export class DeleteProject {
  constructor(private readonly repository: ProjectRepository) {}
  execute(id: string): Promise<void> {
    return this.repository.remove(id)
  }
}

export class DuplicateProject {
  constructor(private readonly repository: ProjectRepository) {}
  execute(id: string, name: string | null, shiftDays: number): Promise<Project> {
    const trimmed = name?.trim() ?? ''
    if (trimmed.length > 200) throw new DomainError(L('O nome do projeto deve ter no máximo 200 caracteres.'))
    return this.repository.duplicate(id, trimmed || null, validateShiftDays(shiftDays))
  }
}

export class MoveProject {
  constructor(private readonly repository: ProjectRepository) {}
  execute(id: string, groupId: string | null): Promise<Project> {
    return this.repository.move(id, groupId)
  }
}

export class ListProjectGroups {
  constructor(private readonly repository: ProjectRepository) {}
  execute(): Promise<ProjectGroup[]> {
    return this.repository.listGroups()
  }
}

export class CreateProjectGroup {
  constructor(private readonly repository: ProjectRepository) {}
  async execute(name: string, parentId: string | null): Promise<ProjectGroup> {
    return this.repository.createGroup(validateGroupName(name), parentId)
  }
}

export class DeleteProjectGroup {
  constructor(private readonly repository: ProjectRepository) {}
  execute(id: string): Promise<void> {
    return this.repository.removeGroup(id)
  }
}
