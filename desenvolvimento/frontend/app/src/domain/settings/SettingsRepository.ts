import type {
  GeneralSettings, LoginType, PublicSettings, SecuritySettings, SsoProvider, SsoProviderInput, SystemSettings,
} from './Settings'

export interface SettingsRepository {
  get(): Promise<SystemSettings>
  getPublic(): Promise<PublicSettings>
  updateGeneral(data: GeneralSettings): Promise<GeneralSettings>
  updateLogin(loginType: LoginType, backgroundImageUrl: string | null): Promise<void>
  updateSecurity(data: SecuritySettings): Promise<SecuritySettings>
  createProvider(data: SsoProviderInput): Promise<SsoProvider>
  updateProvider(id: string, data: SsoProviderInput): Promise<SsoProvider>
  deleteProvider(id: string): Promise<void>
}
