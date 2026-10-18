export type LoginType = 'Single' | 'Sso' | 'Both'
export type SsoProviderType = 'ActiveDirectory' | 'MicrosoftEntraId' | 'Federation'

export interface GeneralSettings {
  appName: string
  supportEmail: string
}

export interface SecuritySettings {
  requirePeriodicPasswordChange: boolean
  passwordValidityDays: number
  maxLoginAttempts: number
  lockoutMinutes: number
  sessionExpirationMinutes: number
}

export interface ActiveDirectoryConfig {
  server: string
  port: number
  useSsl: boolean
  baseDn: string
  domain: string
  bindUser: string
  /** Só enviado ao salvar; a API nunca devolve segredos. Em branco numa edição mantém o atual. */
  bindPassword?: string
  loginAttribute: string
}

export interface EntraIdConfig {
  tenantId: string
  clientId: string
  clientSecret?: string
  redirectUrl: string | null
}

export interface FederationConfig {
  serviceEntityId: string
  providerEntityId: string
  providerLoginUrl: string
  metadataUrl: string | null
  certificate: string
}

export interface SsoProviderInput {
  name: string
  type: SsoProviderType
  active: boolean
  activeDirectory: ActiveDirectoryConfig | null
  entraId: EntraIdConfig | null
  federation: FederationConfig | null
}

export interface SsoProvider extends SsoProviderInput {
  id: string
}

export interface LoginSettings {
  loginType: LoginType
  backgroundImageUrl: string | null
  security: SecuritySettings
  ssoProviders: SsoProvider[]
}

export interface SystemSettings {
  general: GeneralSettings
  login: LoginSettings
}

export interface PublicSsoProvider {
  id: string
  name: string
  type: SsoProviderType
}

/** Dados exibidos na tela de login, antes da autenticação. */
export interface PublicSettings {
  appName: string
  loginType: LoginType
  backgroundImageUrl: string | null
  ssoProviders: PublicSsoProvider[]
}

export const DEFAULT_APP_NAME = 'Project Management'

export const defaultPublicSettings = (): PublicSettings => ({
  appName: DEFAULT_APP_NAME,
  loginType: 'Single',
  backgroundImageUrl: null,
  ssoProviders: [],
})
