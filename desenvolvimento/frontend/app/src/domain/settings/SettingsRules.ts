import { DomainError } from '../shared/DomainError'
import type { GeneralSettings, SecuritySettings, SsoProviderInput } from './Settings'

export const MAX_BACKGROUND_IMAGE_BYTES = 5 * 1024 * 1024
export const ALLOWED_IMAGE_TYPES = ['image/jpeg', 'image/png', 'image/webp']

const blank = (v: string | null | undefined) => !v || !v.trim()
const between = (v: number, min: number, max: number) => Number.isInteger(v) && v >= min && v <= max

export function validateGeneral(g: GeneralSettings): GeneralSettings {
  const appName = (g.appName ?? '').trim()
  if (!appName) throw new DomainError('O nome da aplicação é obrigatório.')
  const supportEmail = (g.supportEmail ?? '').trim()
  if (supportEmail && !/^[^\s@]+@[^\s@]+$/.test(supportEmail)) throw new DomainError('E-mail de suporte inválido.')
  return { appName, supportEmail }
}

export function validateSecurity(s: SecuritySettings): SecuritySettings {
  if (!between(s.passwordValidityDays, 1, 365)) throw new DomainError('Os dias de validade da senha devem estar entre 1 e 365.')
  if (!between(s.maxLoginAttempts, 1, 20)) throw new DomainError('O máximo de tentativas deve estar entre 1 e 20.')
  if (!between(s.lockoutMinutes, 1, 1440)) throw new DomainError('Os minutos de bloqueio devem estar entre 1 e 1440.')
  if (!between(s.sessionExpirationMinutes, 5, 1440)) throw new DomainError('O tempo de expiração da sessão deve estar entre 5 e 1440 minutos.')
  return { ...s }
}

export function validateBackgroundImage(file: { type: string; size: number }): void {
  if (!ALLOWED_IMAGE_TYPES.includes(file.type)) throw new DomainError('Formato inválido. Envie um arquivo JPG, PNG ou WEBP.')
  if (file.size > MAX_BACKGROUND_IMAGE_BYTES) throw new DomainError('Arquivo muito grande. O tamanho máximo é 5 MB.')
}

/** `isNew` define se os segredos são obrigatórios (na edição, em branco = manter o atual). */
export function validateSsoProvider(p: SsoProviderInput, isNew: boolean): SsoProviderInput {
  const need = (v: string | null | undefined, field: string) => {
    if (blank(v)) throw new DomainError(`Informe o campo ${field}.`)
  }
  need(p.name, 'nome do provedor')

  if (p.type === 'ActiveDirectory') {
    const c = p.activeDirectory
    if (!c) throw new DomainError('Dados do Active Directory são obrigatórios.')
    need(c.server, 'servidor'); need(c.baseDn, 'Base DN'); need(c.domain, 'domínio'); need(c.bindUser, 'usuário de bind')
    if (isNew) need(c.bindPassword, 'senha de bind')
  } else if (p.type === 'MicrosoftEntraId') {
    const c = p.entraId
    if (!c) throw new DomainError('Dados do Microsoft EntraID são obrigatórios.')
    need(c.tenantId, 'Tenant ID'); need(c.clientId, 'Client ID')
    if (isNew) need(c.clientSecret, 'Client Secret')
  } else {
    const c = p.federation
    if (!c) throw new DomainError('Dados da federação são obrigatórios.')
    need(c.serviceEntityId, 'Entity ID do serviço'); need(c.providerEntityId, 'Entity ID do provedor')
    need(c.providerLoginUrl, 'URL de login do provedor'); need(c.certificate, 'certificado')
  }
  return { ...p, name: p.name.trim() }
}
