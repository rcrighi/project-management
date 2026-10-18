import type { RepositoryActivity } from '@/domain/sourceControl/RepositoryActivity'
import type { RepositoryActivityRepository } from '@/domain/sourceControl/RepositoryActivityRepository'

export class GetRepositoryActivity {
  constructor(private readonly repository: RepositoryActivityRepository) {}
  execute(projectId: string): Promise<RepositoryActivity[]> {
    return this.repository.forProject(projectId)
  }
}
