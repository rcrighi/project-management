import type { ScmConnection, ScmConnectionInput, ScmTestResult } from '@/domain/sourceControl/ScmConnection'
import type { ScmConnectionRepository } from '@/domain/sourceControl/ScmConnectionRepository'
import type { HttpClient } from '../http/HttpClient'

export class HttpScmConnectionRepository implements ScmConnectionRepository {
  private readonly resource = '/api/settings/repositories/connections'

  constructor(private readonly http: HttpClient) {}

  list(): Promise<ScmConnection[]> {
    return this.http.request('GET', this.resource)
  }
  create(input: ScmConnectionInput): Promise<ScmConnection> {
    return this.http.request('POST', this.resource, input)
  }
  update(id: string, input: ScmConnectionInput): Promise<ScmConnection> {
    return this.http.request('PUT', `${this.resource}/${id}`, input)
  }
  async remove(id: string): Promise<void> {
    await this.http.request('DELETE', `${this.resource}/${id}`)
  }
  test(id: string): Promise<ScmTestResult> {
    return this.http.request('POST', `${this.resource}/${id}/test`)
  }
}
