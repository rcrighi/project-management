import type { RepositoryActivity } from '@/domain/sourceControl/RepositoryActivity'
import type { RepositoryActivityRepository } from '@/domain/sourceControl/RepositoryActivityRepository'
import type { HttpClient } from '../http/HttpClient'

export class HttpRepositoryActivityRepository implements RepositoryActivityRepository {
  constructor(private readonly http: HttpClient) {}

  forProject(projectId: string): Promise<RepositoryActivity[]> {
    return this.http.request('GET', `/api/projects/${projectId}/repositories/activity`)
  }
}
