import { describe, expect, it } from 'vitest'
import type { SsoProviderInput } from '@/domain/settings/Settings'
import { validateBackgroundImage, validateGeneral, validateSecurity, validateSsoProvider } from '@/domain/settings/SettingsRules'
import { DomainError } from '@/domain/shared/DomainError'

const security = { requirePeriodicPasswordChange: false, passwordValidityDays: 90, maxLoginAttempts: 5, lockoutMinutes: 15, sessionExpirationMinutes: 30 }

const adProvider = (over: Partial<NonNullable<SsoProviderInput['activeDirectory']>> = {}): SsoProviderInput => ({
  name: ' AD ', type: 'ActiveDirectory', active: true, entraId: null, federation: null,
  activeDirectory: { server: 'ldap://x', port: 389, useSsl: false, baseDn: 'DC=x', domain: 'x.local', bindUser: 'svc', bindPassword: 'segredo', loginAttribute: 'sAMAccountName', ...over },
})

describe('validateGeneral', () => {
  it('apara o nome e exige preenchimento', () => {
    expect(validateGeneral({ appName: ' App ', supportEmail: '' })).toEqual({ appName: 'App', supportEmail: '' })
    expect(() => validateGeneral({ appName: ' ', supportEmail: '' })).toThrow('O nome da aplicação é obrigatório.')
  })
  it('valida o e-mail de suporte quando informado', () => {
    expect(() => validateGeneral({ appName: 'A', supportEmail: 'x' })).toThrow('E-mail de suporte inválido.')
    expect(validateGeneral({ appName: 'A', supportEmail: 'a@b.c' }).supportEmail).toBe('a@b.c')
  })
})

describe('validateSecurity', () => {
  it('aceita valores dentro dos limites', () => {
    expect(validateSecurity(security)).toEqual(security)
  })
  it.each([
    ['passwordValidityDays', 0], ['passwordValidityDays', 366], ['maxLoginAttempts', 0], ['maxLoginAttempts', 21],
    ['lockoutMinutes', 0], ['sessionExpirationMinutes', 1], ['maxLoginAttempts', 1.5],
  ])('rejeita %s = %s', (field, value) => {
    expect(() => validateSecurity({ ...security, [field]: value })).toThrow(DomainError)
  })
})

describe('validateBackgroundImage', () => {
  it('aceita JPG/PNG/WEBP até 5 MB', () => {
    expect(() => validateBackgroundImage({ type: 'image/png', size: 1000 })).not.toThrow()
  })
  it('rejeita formato inválido e arquivo grande', () => {
    expect(() => validateBackgroundImage({ type: 'image/gif', size: 1 })).toThrow('Formato inválido. Envie um arquivo JPG, PNG ou WEBP.')
    expect(() => validateBackgroundImage({ type: 'image/png', size: 6 * 1024 * 1024 })).toThrow('Arquivo muito grande. O tamanho máximo é 5 MB.')
  })
})

describe('validateSsoProvider', () => {
  it('apara o nome e aceita provedor completo', () => {
    expect(validateSsoProvider(adProvider(), true).name).toBe('AD')
  })
  it('exige a senha de bind só na criação', () => {
    expect(() => validateSsoProvider(adProvider({ bindPassword: '' }), true)).toThrow('Informe o campo senha de bind.')
    expect(() => validateSsoProvider(adProvider({ bindPassword: '' }), false)).not.toThrow()
  })
  it('exige os campos de cada tipo', () => {
    expect(() => validateSsoProvider(adProvider({ server: '' }), true)).toThrow('Informe o campo servidor.')
    expect(() => validateSsoProvider({ name: 'E', type: 'MicrosoftEntraId', active: true, activeDirectory: null, federation: null, entraId: { tenantId: '', clientId: 'c', clientSecret: 's', redirectUrl: null } }, true)).toThrow('Tenant ID')
    expect(() => validateSsoProvider({ name: 'F', type: 'Federation', active: true, activeDirectory: null, entraId: null, federation: null }, true)).toThrow('Dados da federação')
    expect(() => validateSsoProvider({ ...adProvider(), name: ' ' }, true)).toThrow('nome do provedor')
  })
})
