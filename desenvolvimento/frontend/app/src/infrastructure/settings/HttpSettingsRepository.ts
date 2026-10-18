import type {
  GeneralSettings, LoginType, PublicSettings, SecuritySettings, SsoProvider, SsoProviderInput, SystemSettings,
} from '@/domain/settings/Settings'
import type { SettingsRepository } from '@/domain/settings/SettingsRepository'
import type { HttpClient } from '../http/HttpClient'

export class HttpSettingsRepository implements SettingsRepository {
  private readonly resource = '/api/settings'

  constructor(private readonly http: HttpClient) {}

  get(): Promise<SystemSettings> {
    return this.http.request('GET', this.resource)
  }

  getPublic(): Promise<PublicSettings> {
    return this.http.request('GET', `${this.resource}/public`)
  }

  updateGeneral(data: GeneralSettings): Promise<GeneralSettings> {
    return this.http.request('PUT', `${this.resource}/general`, data)
  }

  async updateLogin(loginType: LoginType, backgroundImageUrl: string | null): Promise<void> {
    await this.http.request('PUT', `${this.resource}/login`, { loginType, backgroundImageUrl })
  }

  updateSecurity(data: SecuritySettings): Promise<SecuritySettings> {
    return this.http.request('PUT', `${this.resource}/login/security`, data)
  }

  createProvider(data: SsoProviderInput): Promise<SsoProvider> {
    return this.http.request('POST', `${this.resource}/login/sso-providers`, data)
  }

  updateProvider(id: string, data: SsoProviderInput): Promise<SsoProvider> {
    return this.http.request('PUT', `${this.resource}/login/sso-providers/${id}`, data)
  }

  async deleteProvider(id: string): Promise<void> {
    await this.http.request('DELETE', `${this.resource}/login/sso-providers/${id}`)
  }
}
