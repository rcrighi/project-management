import type { ProjectCost, Resource, ResourceInput } from './Resource'

/** Os recursos pertencem a um projeto: cada projeto tem o seu próprio grupo. */
export interface ResourceRepository {
  list(projectId: string): Promise<Resource[]>
  create(projectId: string, input: ResourceInput): Promise<Resource>
  update(projectId: string, id: string, input: ResourceInput): Promise<Resource>
  remove(projectId: string, id: string): Promise<void>
  projectCost(projectId: string): Promise<ProjectCost>
}
