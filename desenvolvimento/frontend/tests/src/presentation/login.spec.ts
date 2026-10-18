import { flushPromises, mount } from '@vue/test-utils'
import { describe, expect, it, vi } from 'vitest'
import { createRouter, createMemoryHistory } from 'vue-router'
import { Login } from '@/application/auth/LoginUseCase'
import { Credentials } from '@/domain/auth/Credentials'
import type { SessionStorage } from '@/domain/auth/AuthRepository'
import { BrowserSessionStorage } from '@/infrastructure/auth/BrowserSessionStorage'
import { EndpointSettings } from '@/infrastructure/http/EndpointSettings'
import { useLogin } from '@/presentation/composables/useLogin'

class MemoryStorage implements Storage {
  private m = new Map<string, string>()
  get length() { return this.m.size }
  clear() { this.m.clear() }
  getItem(k: string) { return this.m.get(k) ?? null }
  key(i: number) { return [...this.m.keys()][i] ?? null }
  removeItem(k: string) { this.m.delete(k) }
  setItem(k: string, v: string) { this.m.set(k, v) }
}

function deps(loginImpl = vi.fn().mockResolvedValue({ token: 't', name: 'Admin', login: 'admin', expiresAt: '2999-01-01T00:00:00Z' })) {
  const saved: unknown[] = []
  const storage: SessionStorage = { save: (s) => saved.push(s), load: () => null, clear: () => {} }
  return {
    saved,
    loginImpl,
    login: new Login({ login: loginImpl }, storage),
    endpointSettings: new EndpointSettings(new MemoryStorage()),
  }
}

describe('Credentials', () => {
  it('exige login e senha', () => {
    expect(() => Credentials.create(' ', 'x')).toThrow('Informe o login.')
    expect(() => Credentials.create('a', '')).toThrow('Informe a senha.')
    expect(Credentials.create(' a ', 'x').login).toBe('a')
  })
})

describe('Login use case', () => {
  it('autentica e guarda a sessão', async () => {
    const d = deps()
    await d.login.execute('ana', '123')
    expect(d.saved).toEqual([{ token: 't', name: 'Admin', login: 'admin', expiresAt: '2999-01-01T00:00:00Z' }])
  })
  it('não chama a API com credenciais inválidas', async () => {
    const d = deps()
    await expect(d.login.execute('', '')).rejects.toThrow()
    expect(d.loginImpl).not.toHaveBeenCalled()
  })
})

describe('BrowserSessionStorage', () => {
  const session = { token: 't', name: 'A', login: 'a', expiresAt: '2999-01-01T00:00:00Z' }

  it('salva, carrega e limpa a sessão', () => {
    const s = new BrowserSessionStorage(new MemoryStorage())
    s.save(session)
    expect(s.load()).toEqual(session)
    s.clear()
    expect(s.load()).toBeNull()
  })

  it('descarta sessão expirada', () => {
    const s = new BrowserSessionStorage(new MemoryStorage())
    s.save({ ...session, expiresAt: '2000-01-01T00:00:00Z' })
    expect(s.load()).toBeNull()
  })
})

describe('useLogin', () => {
  it('retorna true em sucesso e false com erro exposto', async () => {
    expect(await useLogin(deps()).submit('a', 'b')).toBe(true)
    const s = useLogin(deps(vi.fn().mockRejectedValue(new Error('Credenciais inválidas.'))))
    expect(await s.submit('a', 'b')).toBe(false)
    expect(s.error.value).toBe('Credenciais inválidas.')
  })
  it('restaura o endpoint padrão', () => {
    const d = deps()
    d.endpointSettings.set('http://x/')
    expect(d.endpointSettings.get()).toBe('http://x')
    const s = useLogin(d)
    s.restoreEndpoint()
    expect(d.endpointSettings.get()).toBe('')
    expect(s.info.value).toBe('Endpoint padrão restaurado.')
  })
})

describe('LoginView', () => {
  it('mostra erro de validação ao enviar vazio e renderiza os elementos', async () => {
    const { default: LoginView } = await import('@/presentation/views/LoginView.vue')
    const router = createRouter({ history: createMemoryHistory(), routes: [{ path: '/', component: LoginView }] })
    const w = mount(LoginView, { global: { plugins: [router] } })
    expect(w.text()).toContain('Efetuar login')
    expect(w.text()).toContain('Esqueci minha senha')
    expect(w.text()).toContain('Versão: 1.0.0')
    await w.find('form').trigger('submit')
    await flushPromises()
    expect(w.find('[data-test=error]').text()).toBe('Informe o login.')
  })
})
