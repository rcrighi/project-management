import { describe, expect, it, vi } from 'vitest'
import { HttpSettingsRepository } from '@/infrastructure/settings/HttpSettingsRepository'

describe('HttpSettingsRepository', () => {
  it('usa os verbos e rotas corretos', async () => {
    const http = { request: vi.fn().mockResolvedValue({}) }
    const repo = new HttpSettingsRepository(http)
    const provider = { name: 'AD', type: 'ActiveDirectory' as const, active: true, activeDirectory: null, entraId: null, federation: null }
    await repo.get()
    await repo.getPublic()
    await repo.updateGeneral({ appName: 'A', supportEmail: '' })
    await repo.updateLogin('Both', null)
    await repo.updateSecurity({ requirePeriodicPasswordChange: false, passwordValidityDays: 90, maxLoginAttempts: 5, lockoutMinutes: 15, sessionExpirationMinutes: 30 })
    await repo.createProvider(provider)
    await repo.updateProvider('1', provider)
    await repo.deleteProvider('1')
    expect(http.request.mock.calls.map((c) => [c[0], c[1]])).toEqual([
      ['GET', '/api/settings'],
      ['GET', '/api/settings/public'],
      ['PUT', '/api/settings/general'],
      ['PUT', '/api/settings/login'],
      ['PUT', '/api/settings/login/security'],
      ['POST', '/api/settings/login/sso-providers'],
      ['PUT', '/api/settings/login/sso-providers/1'],
      ['DELETE', '/api/settings/login/sso-providers/1'],
    ])
    expect(http.request.mock.calls[3][2]).toEqual({ loginType: 'Both', backgroundImageUrl: null })
  })
})
