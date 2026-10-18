import { EMPTY_COST, validateResource, type ProjectCost, type Resource, type ResourceInput } from '@/domain/resources/Resource'
import type { ResourceRepository } from '@/domain/resources/ResourceRepository'

export class ListResources {
  constructor(private readonly repository: ResourceRepository) {}
  execute(projectId: string): Promise<Resource[]> {
    return this.repository.list(projectId)
  }
}

export class SaveResource {
  constructor(private readonly repository: ResourceRepository) {}
  /** Cria quando `id` é nulo; caso contrário atualiza. */
  execute(projectId: string, id: string | null, input: ResourceInput): Promise<Resource> {
    const valid = validateResource(input)
    return id ? this.repository.update(projectId, id, valid) : this.repository.create(projectId, valid)
  }
}

export class DeleteResource {
  constructor(private readonly repository: ResourceRepository) {}
  execute(projectId: string, id: string): Promise<void> {
    return this.repository.remove(projectId, id)
  }
}

export class GetProjectCost {
  constructor(private readonly repository: ResourceRepository) {}
  async execute(projectId: string): Promise<ProjectCost> {
    const cost = await this.repository.projectCost(projectId)
    return { ...EMPTY_COST, ...cost }
  }
}
