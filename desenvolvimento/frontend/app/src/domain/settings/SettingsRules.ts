import { DomainError } from '../shared/DomainError'
import type { GeneralSettings, SecuritySettings, SsoProviderInput } from './Settings'
import { L, LF } from '../shared/Localization'

export const MAX_BACKGROUND_IMAGE_BYTES = 5 * 1024 * 1024
export const ALLOWED_IMAGE_TYPES = ['image/jpeg', 'image/png', 'image/webp']

const blank = (v: string | null | undefined) => !v || !v.trim()
const between = (v: number, min: number, max: number) => Number.isInteger(v) && v >= min && v <= max

export function validateGeneral(g: GeneralSettings): GeneralSettings {
  const appName = (g.appName ?? '').trim()
  if (!appName) throw new DomainError(L('O nome da aplicação é obrigatório.'))
  const supportEmail = (g.supportEmail ?? '').trim()
  if (supportEmail && !/^[^\s@]+@[^\s@]+$/.test(supportEmail)) throw new DomainError(L('E-mail de suporte inválido.'))
  return { appName, supportEmail }
}

export function validateSecurity(s: SecuritySettings): SecuritySettings {
  if (!between(s.passwordValidityDays, 1, 365)) throw new DomainError(L('Os dias de validade da senha devem estar entre 1 e 365.'))
  if (!between(s.maxLoginAttempts, 1, 20)) throw new DomainError(L('O máximo de tentativas deve estar entre 1 e 20.'))
  if (!between(s.lockoutMinutes, 1, 1440)) throw new DomainError(L('Os minutos de bloqueio devem estar entre 1 e 1440.'))
  if (!between(s.sessionExpirationMinutes, 5, 1440)) throw new DomainError(L('O tempo de expiração da sessão deve estar entre 5 e 1440 minutos.'))
  return { ...s }
}

export function validateBackgroundImage(file: { type: string; size: number }): void {
  if (!ALLOWED_IMAGE_TYPES.includes(file.type)) throw new DomainError(L('Formato inválido. Envie um arquivo JPG, PNG ou WEBP.'))
  if (file.size > MAX_BACKGROUND_IMAGE_BYTES) throw new DomainError(L('Arquivo muito grande. O tamanho máximo é 5 MB.'))
}

/** `isNew` define se os segredos são obrigatórios (na edição, em branco = manter o atual). */
export function validateSsoProvider(p: SsoProviderInput, isNew: boolean): SsoProviderInput {
  const need = (v: string | null | undefined, field: string) => {
    if (blank(v)) throw new DomainError(LF('Informe o campo {field}.', { field }))
  }
  need(p.name, L('nome do provedor'))

  if (p.type === 'ActiveDirectory') {
    const c = p.activeDirectory
    if (!c) throw new DomainError(L('Dados do Active Directory são obrigatórios.'))
    need(c.server, 'servidor'); need(c.baseDn, L('Base DN')); need(c.domain, L('domínio')); need(c.bindUser, L('usuário de bind'))
    if (isNew) need(c.bindPassword, L('senha de bind'))
  } else if (p.type === 'MicrosoftEntraId') {
    const c = p.entraId
    if (!c) throw new DomainError(L('Dados do Microsoft EntraID são obrigatórios.'))
    need(c.tenantId, L('Tenant ID')); need(c.clientId, L('Client ID'))
    if (isNew) need(c.clientSecret, L('Client Secret'))
  } else {
    const c = p.federation
    if (!c) throw new DomainError(L('Dados da federação são obrigatórios.'))
    need(c.serviceEntityId, L('Entity ID do serviço')); need(c.providerEntityId, L('Entity ID do provedor'))
    need(c.providerLoginUrl, L('URL de login do provedor')); need(c.certificate, 'certificado')
  }
  return { ...p, name: p.name.trim() }
}
