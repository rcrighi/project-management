import { DomainError } from '../shared/DomainError'
import { L, localized } from '../shared/Localization'

/** Proteção da conexão com o servidor SMTP. */
export type SmtpSecurity = 'None' | 'StartTls' | 'Ssl'

export const SECURITY_OPTIONS: { value: SmtpSecurity; label: string; hint: string; port: number }[] = localized([
  { value: 'StartTls', label: 'STARTTLS', hint: 'Recomendado. Conecta e eleva para TLS (porta 587).', port: 587 },
  { value: 'Ssl', label: 'SSL/TLS', hint: 'TLS desde o início da conexão (porta 465).', port: 465 },
  { value: 'None', label: 'Nenhuma', hint: 'Sem criptografia (porta 25). Só em rede interna confiável.', port: 25 },
])

export interface NotificationSettings {
  enabled: boolean
  host: string
  port: number
  security: SmtpSecurity
  username: string
  /** A senha nunca é devolvida: só se sabe se existe uma guardada. */
  hasPassword: boolean
  fromName: string
  fromEmail: string
}

/** Dados enviados ao salvar ou testar. `password` vazio mantém a guardada; `clearPassword` a remove. */
export interface NotificationSettingsInput {
  enabled: boolean
  host: string
  port: number
  security: SmtpSecurity
  username: string
  password: string
  clearPassword: boolean
  fromName: string
  fromEmail: string
}

export interface TestEmailResult { sent: boolean; message: string }

export const DEFAULT_NOTIFICATION_SETTINGS: NotificationSettings = {
  enabled: false, host: '', port: 587, security: 'StartTls', username: '', hasPassword: false, fromName: '', fromEmail: '',
}

export interface SmtpPreset { id: string; label: string; host: string; port: number; security: SmtpSecurity; usernameHint?: string; note: string }

/** Atalhos que preenchem servidor, porta e segurança dos provedores mais comuns. */
export const SMTP_PRESETS: SmtpPreset[] = localized([
  { id: 'gmail', label: 'Gmail', host: 'smtp.gmail.com', port: 587, security: 'StartTls', note: 'Use uma senha de aplicativo (verificação em duas etapas).' },
  { id: 'microsoft365', label: 'Microsoft 365', host: 'smtp.office365.com', port: 587, security: 'StartTls', note: 'O SMTP autenticado precisa estar habilitado na caixa de e-mail.' },
  { id: 'outlook', label: 'Outlook.com', host: 'smtp-mail.outlook.com', port: 587, security: 'StartTls', note: 'Use o e-mail completo como usuário.' },
  { id: 'ses', label: 'Amazon SES', host: 'email-smtp.us-east-1.amazonaws.com', port: 587, security: 'StartTls', note: 'Use as credenciais SMTP do SES e ajuste a região no servidor.' },
  { id: 'sendgrid', label: 'SendGrid', host: 'smtp.sendgrid.net', port: 587, security: 'StartTls', usernameHint: 'apikey', note: 'O usuário é "apikey" e a senha é a chave de API.' },
  { id: 'mailgun', label: 'Mailgun', host: 'smtp.mailgun.org', port: 587, security: 'StartTls', note: 'Use as credenciais SMTP do domínio.' },
  { id: 'zoho', label: 'Zoho', host: 'smtp.zoho.com', port: 465, security: 'Ssl', note: 'Use o e-mail completo como usuário.' },
])

const isEmail = (v: string) => /^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(v)

/** Valida e normaliza a conta; com as notificações desativadas aceita campos em branco. */
export function validateNotificationSettings(input: NotificationSettingsInput, requireComplete = input.enabled): NotificationSettingsInput {
  const host = input.host.trim()
  const fromEmail = input.fromEmail.trim()
  const port = Number(input.port)
  if (host.length > 255) throw new DomainError(L('O servidor SMTP deve ter no máximo 255 caracteres.'))
  if (!Number.isInteger(port) || port < 1 || port > 65535) throw new DomainError(L('A porta deve estar entre 1 e 65535.'))
  if (input.username.trim().length > 200) throw new DomainError(L('O usuário deve ter no máximo 200 caracteres.'))
  if (input.fromName.trim().length > 100) throw new DomainError(L('O nome do remetente deve ter no máximo 100 caracteres.'))
  if (fromEmail && !isEmail(fromEmail)) throw new DomainError(L('E-mail do remetente inválido.'))
  if (requireComplete) {
    if (!host) throw new DomainError(L('Informe o servidor SMTP.'))
    if (!fromEmail) throw new DomainError(L('Informe o e-mail do remetente.'))
  }
  return { ...input, host, port, username: input.username.trim(), fromName: input.fromName.trim(), fromEmail }
}

export function validateTestRecipient(to: string): string {
  const email = to.trim()
  if (!isEmail(email)) throw new DomainError(L('Informe um e-mail de destino válido para o teste.'))
  return email
}

/** Resumo para o selo de situação da conta. */
export function accountSummary(s: NotificationSettings): string {
  if (!s.host) return L('Nenhuma conta configurada')
  return `${s.username || s.fromEmail || 'sem usuário'} @ ${s.host}:${s.port}`
}
