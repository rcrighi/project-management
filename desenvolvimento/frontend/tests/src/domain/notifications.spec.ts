import { describe, expect, it } from 'vitest'
import { SMTP_PRESETS, accountSummary, validateNotificationSettings, validateTestRecipient, DEFAULT_NOTIFICATION_SETTINGS, type NotificationSettingsInput } from '@/domain/notifications/Notification'
import { DomainError } from '@/domain/shared/DomainError'

const input = (over: Partial<NotificationSettingsInput> = {}): NotificationSettingsInput => ({
  enabled: true, host: ' smtp.exemplo.com ', port: 587, security: 'StartTls', username: ' robo@exemplo.com ', password: '', clearPassword: false, fromName: ' Kronyx ', fromEmail: ' robo@exemplo.com ', ...over,
})

describe('validateNotificationSettings', () => {
  it('apara os textos', () => {
    expect(validateNotificationSettings(input())).toMatchObject({ host: 'smtp.exemplo.com', username: 'robo@exemplo.com', fromName: 'Kronyx', fromEmail: 'robo@exemplo.com' })
  })
  it.each([
    [{ host: ' ' }, 'Informe o servidor SMTP.'],
    [{ fromEmail: '' }, 'Informe o e-mail do remetente.'],
    [{ fromEmail: 'sem-arroba' }, 'E-mail do remetente inválido.'],
    [{ port: 0 }, 'A porta deve estar entre 1 e 65535.'],
    [{ port: 70000 }, 'A porta deve estar entre 1 e 65535.'],
    [{ port: 25.5 }, 'A porta deve estar entre 1 e 65535.'],
    [{ host: 'x'.repeat(256) }, 'no máximo 255'],
  ])('rejeita %j', (over, msg) => {
    expect(() => validateNotificationSettings(input(over))).toThrow(DomainError)
    expect(() => validateNotificationSettings(input(over))).toThrow(msg)
  })
  it('desativado aceita servidor e remetente em branco, mas não valores inválidos', () => {
    expect(() => validateNotificationSettings(input({ enabled: false, host: '', fromEmail: '' }))).not.toThrow()
    expect(() => validateNotificationSettings(input({ enabled: false, port: 0 }))).toThrow()
  })
  it('o teste exige servidor e remetente mesmo desativado', () => {
    expect(() => validateNotificationSettings(input({ enabled: false, host: '' }), true)).toThrow('Informe o servidor SMTP.')
  })
})

describe('validateTestRecipient / resumo / presets', () => {
  it('valida o e-mail de destino', () => {
    expect(validateTestRecipient(' a@b.com ')).toBe('a@b.com')
    expect(() => validateTestRecipient('invalido')).toThrow('e-mail de destino válido')
  })
  it('resume a conta configurada', () => {
    expect(accountSummary(DEFAULT_NOTIFICATION_SETTINGS)).toBe('Nenhuma conta configurada')
    expect(accountSummary({ ...DEFAULT_NOTIFICATION_SETTINGS, host: 'smtp.x.com', port: 465, username: 'u@x.com' })).toBe('u@x.com @ smtp.x.com:465')
  })
  it('presets têm servidor, porta válida e segurança coerente com a porta', () => {
    for (const p of SMTP_PRESETS) {
      expect(p.host).toMatch(/\./)
      expect(p.port).toBeGreaterThan(0)
      expect(p.security === 'Ssl' ? p.port === 465 : p.port === 587).toBe(true)
    }
  })
})
