import type { RepositoryActivity } from './RepositoryActivity'

export interface RepositoryActivityRepository {
  forProject(projectId: string): Promise<RepositoryActivity[]>
}
