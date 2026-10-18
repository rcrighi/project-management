import type { AiAccount, AiAccountInput, AiCliStatus, AiLoginStatus, AiModels, AiProvider, AiTestResult } from '@/domain/ai/AiAccount'
import type { AiAccountRepository } from '@/domain/ai/AiAccountRepository'
import type { HttpClient } from '../http/HttpClient'

export class HttpAiAccountRepository implements AiAccountRepository {
  private readonly resource = '/api/settings/ai/accounts'

  constructor(private readonly http: HttpClient) {}

  list(): Promise<AiAccount[]> {
    return this.http.request('GET', this.resource)
  }
  create(input: AiAccountInput): Promise<AiAccount> {
    return this.http.request('POST', this.resource, input)
  }
  update(id: string, input: AiAccountInput): Promise<AiAccount> {
    return this.http.request('PUT', `${this.resource}/${id}`, input)
  }
  async remove(id: string): Promise<void> {
    await this.http.request('DELETE', `${this.resource}/${id}`)
  }
  models(id: string): Promise<AiModels> {
    return this.http.request('GET', `${this.resource}/${id}/models`)
  }
  startLogin(provider: AiProvider): Promise<AiLoginStatus> {
    return this.http.request('POST', `/api/settings/ai/cli/${provider}/login`)
  }
  getLogin(id: string): Promise<AiLoginStatus> {
    return this.http.request('GET', `/api/settings/ai/cli/login/${id}`)
  }
  submitLoginCode(id: string, code: string): Promise<AiLoginStatus> {
    return this.http.request('POST', `/api/settings/ai/cli/login/${id}/code`, { code })
  }
  async cancelLogin(id: string): Promise<void> {
    await this.http.request('DELETE', `/api/settings/ai/cli/login/${id}`)
  }
  async logout(provider: AiProvider): Promise<void> {
    await this.http.request('POST', `/api/settings/ai/cli/${provider}/logout`)
  }
  cliStatus(): Promise<AiCliStatus[]> {
    return this.http.request('GET', '/api/settings/ai/cli-status')
  }
  test(id: string): Promise<AiTestResult> {
    return this.http.request('POST', `${this.resource}/${id}/test`)
  }
}
