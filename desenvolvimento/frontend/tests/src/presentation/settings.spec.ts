import { flushPromises, mount } from '@vue/test-utils'
import { describe, expect, it, vi } from 'vitest'
import { createMemoryHistory, createRouter } from 'vue-router'
import {
  DeleteSsoProvider, GetPublicSettings, GetSettings, SaveSsoProvider,
  UpdateGeneralSettings, UpdateLoginSettings, UpdateSecuritySettings,
} from '@/application/settings/SettingsUseCases'
import type { SettingsRepository } from '@/domain/settings/SettingsRepository'
import type { SsoProvider, SsoProviderInput, SystemSettings } from '@/domain/settings/Settings'
import { useAppIdentity } from '@/presentation/composables/useAppIdentity'
import { usePublicSettings } from '@/presentation/composables/usePublicSettings'
import { useSettings } from '@/presentation/composables/useSettings'
import ConfirmDialog from '@/presentation/components/ConfirmDialog.vue'
import SettingsAccordion from '@/presentation/components/SettingsAccordion.vue'
import SsoProviderModal from '@/presentation/components/SsoProviderModal.vue'
import StatusBadge from '@/presentation/components/StatusBadge.vue'
import ToggleSwitch from '@/presentation/components/ToggleSwitch.vue'

const baseSettings = (): SystemSettings => ({
  general: { appName: 'Project Management', supportEmail: '' },
  login: {
    loginType: 'Single', backgroundImageUrl: null, ssoProviders: [],
    security: { requirePeriodicPasswordChange: false, passwordValidityDays: 90, maxLoginAttempts: 5, lockoutMinutes: 15, sessionExpirationMinutes: 30 },
  },
})

class FakeSettingsRepository implements SettingsRepository {
  data = baseSettings()
  calls: string[] = []
  async get() { return structuredClone(this.data) }
  async getPublic() { return { appName: this.data.general.appName, loginType: this.data.login.loginType, backgroundImageUrl: this.data.login.backgroundImageUrl, ssoProviders: [] } }
  async updateGeneral(d: SystemSettings['general']) { this.calls.push('general'); this.data.general = d; return d }
  async updateLogin(t: SystemSettings['login']['loginType'], img: string | null) { this.calls.push('login'); this.data.login.loginType = t; this.data.login.backgroundImageUrl = img }
  async updateSecurity(d: SystemSettings['login']['security']) { this.calls.push('security'); this.data.login.security = d; return d }
  async createProvider(d: SsoProviderInput) { this.calls.push('create'); const p = { ...d, id: String(this.data.login.ssoProviders.length + 1) } as SsoProvider; this.data.login.ssoProviders.push(p); return p }
  async updateProvider(id: string, d: SsoProviderInput) { this.calls.push('update'); const p = { ...d, id } as SsoProvider; this.data.login.ssoProviders = this.data.login.ssoProviders.map((x) => (x.id === id ? p : x)); return p }
  async deleteProvider(id: string) { this.calls.push('delete'); this.data.login.ssoProviders = this.data.login.ssoProviders.filter((x) => x.id !== id) }
}

function deps(repo = new FakeSettingsRepository()) {
  return {
    repo,
    getSettings: new GetSettings(repo),
    getPublicSettings: new GetPublicSettings(repo),
    updateGeneralSettings: new UpdateGeneralSettings(repo),
    updateLoginSettings: new UpdateLoginSettings(repo),
    updateSecuritySettings: new UpdateSecuritySettings(repo),
    saveSsoProvider: new SaveSsoProvider(repo),
    deleteSsoProvider: new DeleteSsoProvider(repo),
  }
}

const adInput = (name = 'AD'): SsoProviderInput => ({
  name, type: 'ActiveDirectory', active: true, entraId: null, federation: null,
  activeDirectory: { server: 'ldap://x', port: 389, useSsl: false, baseDn: 'DC=x', domain: 'x.local', bindUser: 'svc', bindPassword: 's', loginAttribute: 'sAMAccountName' },
})

describe('casos de uso de configuração', () => {
  it('validam antes de chamar o repositório', async () => {
    const d = deps()
    await expect(d.updateGeneralSettings.execute({ appName: '', supportEmail: '' })).rejects.toThrow()
    await expect(d.updateSecuritySettings.execute({ ...baseSettings().login.security, maxLoginAttempts: 0 })).rejects.toThrow()
    await expect(d.saveSsoProvider.execute(null, { ...adInput(), name: '' })).rejects.toThrow()
    expect(d.repo.calls).toEqual([])
  })

  it('SaveSsoProvider cria sem id e atualiza com id', async () => {
    const d = deps()
    await d.saveSsoProvider.execute(null, adInput())
    await d.saveSsoProvider.execute('1', { ...adInput('AD2'), activeDirectory: { ...adInput().activeDirectory!, bindPassword: '' } })
    expect(d.repo.calls).toEqual(['create', 'update'])
  })

  it('UpdateLoginSettings normaliza imagem vazia para null', async () => {
    const d = deps()
    await d.updateLoginSettings.execute('Both', '  ')
    expect(d.repo.data.login.backgroundImageUrl).toBeNull()
  })
})

describe('useSettings', () => {
  it('carrega e atualiza a identidade da aplicação ao salvar o nome', async () => {
    const s = useSettings(deps())
    await s.load()
    expect(s.settings.value?.general.appName).toBe('Project Management')
    expect(await s.saveGeneral({ appName: 'Acme', supportEmail: '' })).toBe(true)
    expect(s.notice.value).toBe('As configurações gerais foram salvas.')
    expect(s.settings.value?.general.appName).toBe('Acme')
    expect(useAppIdentity().appName.value).toBe('Acme')
  })

  it('expõe erro de validação sem lançar', async () => {
    const s = useSettings(deps())
    await s.load()
    expect(await s.saveGeneral({ appName: ' ', supportEmail: '' })).toBe(false)
    expect(s.error.value).toBe('O nome da aplicação é obrigatório.')
    expect(s.saving.value).toBeNull()
  })

  it('cria, edita e exclui provedores recarregando a lista', async () => {
    const s = useSettings(deps())
    await s.load()
    await s.saveProvider(null, adInput())
    expect(s.settings.value?.login.ssoProviders).toHaveLength(1)
    expect(s.notice.value).toContain('cadastrado')
    await s.saveProvider('1', adInput('AD novo'))
    expect(s.notice.value).toContain('atualizado')
    await s.removeProvider('1')
    expect(s.settings.value?.login.ssoProviders).toHaveLength(0)
  })

  it('informa falha de carregamento', async () => {
    const d = deps()
    d.getSettings = { execute: vi.fn().mockRejectedValue(new Error('fora do ar')) } as unknown as GetSettings
    const s = useSettings(d)
    await s.load()
    expect(s.loadError.value).toBe('fora do ar')
    expect(s.loading.value).toBe(false)
  })
})

describe('usePublicSettings', () => {
  it('usa os padrões quando a API falha', async () => {
    const getPublicSettings = { execute: vi.fn().mockRejectedValue(new Error('x')) } as unknown as GetPublicSettings
    const Comp = { setup: () => usePublicSettings({ getPublicSettings }), template: '<div />' }
    const w = mount(Comp)
    await flushPromises()
    expect((w.vm as unknown as { settings: { appName: string } }).settings.appName).toBe('Project Management')
  })
})

describe('componentes de configuração', () => {
  it('SettingsAccordion abre e fecha', async () => {
    const w = mount(SettingsAccordion, { props: { title: 'T', open: false, badge: '2 itens' }, slots: { default: '<p>conteúdo</p>' } })
    expect(w.find('[data-test=accordion-body]').exists()).toBe(false)
    expect(w.text()).toContain('2 itens')
    await w.find('[data-test=accordion-head]').trigger('click')
    expect(w.emitted('update:open')?.[0]).toEqual([true])
    await w.setProps({ open: true })
    expect(w.find('[data-test=accordion-body]').text()).toBe('conteúdo')
  })

  it('ToggleSwitch emite o novo valor', async () => {
    const w = mount(ToggleSwitch, { props: { modelValue: false, label: 'Ativo' } })
    await w.find('[data-test=toggle]').setValue(true)
    expect(w.emitted('update:modelValue')?.[0]).toEqual([true])
  })

  it('StatusBadge mostra Ativo/Inativo', () => {
    expect(mount(StatusBadge, { props: { active: true } }).text()).toBe('Ativo')
    expect(mount(StatusBadge, { props: { active: false } }).text()).toBe('Inativo')
  })

  it('ConfirmDialog emite confirmar e cancelar', async () => {
    const w = mount(ConfirmDialog, { props: { open: true, message: 'Excluir X?' }, attachTo: document.body })
    document.querySelector<HTMLButtonElement>('[data-test=confirm-ok]')!.click()
    document.querySelector<HTMLButtonElement>('[data-test=confirm-cancel]')!.click()
    expect(w.emitted('confirm')).toHaveLength(1)
    expect(w.emitted('cancel')).toHaveLength(1)
    w.unmount()
  })

  it('SsoProviderModal envia os dados do tipo escolhido', async () => {
    const w = mount(SsoProviderModal, { props: { open: true, provider: null }, attachTo: document.body })
    const q = (sel: string) => document.querySelector<HTMLInputElement>(sel)!
    q('[data-test=sso-name]').value = 'AD Corp'; q('[data-test=sso-name]').dispatchEvent(new Event('input'))
    q('[data-test=ad-server]').value = 'ldap://ad'; q('[data-test=ad-server]').dispatchEvent(new Event('input'))
    q('[data-test=ad-password]').value = 'pw'; q('[data-test=ad-password]').dispatchEvent(new Event('input'))
    document.querySelector<HTMLFormElement>('form')!.dispatchEvent(new Event('submit'))
    await flushPromises()
    const [payload] = w.emitted('save')![0] as [SsoProviderInput]
    expect(payload).toMatchObject({ name: 'AD Corp', type: 'ActiveDirectory', entraId: null, federation: null })
    expect(payload.activeDirectory).toMatchObject({ server: 'ldap://ad', bindPassword: 'pw', port: 389 })
    w.unmount()
  })

  it('SsoProviderModal em edição mostra excluir e não exige a senha', async () => {
    const provider: SsoProvider = { ...adInput(), id: '9', activeDirectory: { ...adInput().activeDirectory!, bindPassword: undefined } }
    const w = mount(SsoProviderModal, { props: { open: true, provider }, attachTo: document.body })
    expect(document.body.textContent).toContain('Editar provedor de SSO')
    document.querySelector<HTMLButtonElement>('[data-test=sso-delete]')!.click()
    expect(w.emitted('delete')).toHaveLength(1)
    w.unmount()
  })
})

describe('SettingsView', () => {
  it('carrega da API e alterna entre Geral e Login', async () => {
    vi.stubGlobal('fetch', vi.fn().mockImplementation(async (url: string) =>
      new Response(JSON.stringify(url.endsWith('/public') ? { appName: 'Project Management', loginType: 'Single', backgroundImageUrl: null, ssoProviders: [] } : baseSettings()), { status: 200, headers: { 'Content-Type': 'application/json' } })))
    const { default: SettingsView } = await import('@/presentation/views/SettingsView.vue')
    const router = createRouter({ history: createMemoryHistory(), routes: [{ path: '/', component: SettingsView }] })
    const w = mount(SettingsView, { global: { plugins: [router], stubs: { RouterLink: true } } })
    await flushPromises()
    expect(w.text()).toContain('Configurações do Sistema')
    expect((w.find('[data-test=app-name]').element as HTMLInputElement).value).toBe('Project Management')

    await w.find('[data-test=category-login]').trigger('click')
    expect(w.text()).toContain('Tipo de login')
    expect(w.text()).toContain('Provedores de SSO')
    expect(w.text()).toContain('0 provedores')
    vi.unstubAllGlobals()
  })

  it('mostra erro quando a API falha', async () => {
    vi.stubGlobal('fetch', vi.fn().mockImplementation(async () => new Response(JSON.stringify({ detail: 'Serviço fora do ar' }), { status: 500 })))
    const { default: SettingsView } = await import('@/presentation/views/SettingsView.vue')
    const router = createRouter({ history: createMemoryHistory(), routes: [{ path: '/', component: SettingsView }] })
    const w = mount(SettingsView, { global: { plugins: [router], stubs: { RouterLink: true } } })
    await flushPromises()
    expect(w.find('[data-test=load-error]').text()).toBe('Serviço fora do ar')
    vi.unstubAllGlobals()
  })
})
