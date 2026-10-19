import { ref } from 'vue'
import type {
  GeneralSettings, LoginType, SecuritySettings, SsoProviderInput, SystemSettings,
} from '@/domain/settings/Settings'
import type { Container } from '@/infrastructure/di/container'
import { useAppIdentity } from './useAppIdentity'
import { translate as tr, translateLiteral as tl } from '../i18n'

type SettingsDeps = Pick<
  Container,
  | 'getSettings' | 'updateGeneralSettings' | 'updateLoginSettings' | 'updateSecuritySettings'
  | 'saveSsoProvider' | 'deleteSsoProvider'
>

export function useSettings(deps: SettingsDeps) {
  const settings = ref<SystemSettings | null>(null)
  const loading = ref(true)
  const loadError = ref('')
  const saving = ref<string | null>(null)
  const error = ref('')
  const notice = ref('')
  const { setAppName } = useAppIdentity()

  const message = (e: unknown, fallback: string) => (e instanceof Error ? e.message : fallback)

  async function load() {
    loading.value = true
    loadError.value = ''
    try {
      settings.value = await deps.getSettings.execute()
      setAppName(settings.value.general.appName)
    } catch (e) {
      loadError.value = message(e, tl('Não foi possível carregar as configurações do sistema.'))
    } finally {
      loading.value = false
    }
  }

  /** Executa uma gravação, controlando estado de "salvando", erro e mensagem de sucesso. */
  async function save(key: string, success: string, fallback: string, action: () => Promise<void>): Promise<boolean> {
    saving.value = key
    error.value = ''
    notice.value = ''
    try {
      await action()
      notice.value = success
      return true
    } catch (e) {
      error.value = message(e, fallback)
      return false
    } finally {
      saving.value = null
    }
  }

  const saveGeneral = (data: GeneralSettings) =>
    save('general', tl('As configurações gerais foram salvas.'), tl('Não foi possível salvar as configurações gerais.'), async () => {
      const saved = await deps.updateGeneralSettings.execute(data)
      if (settings.value) settings.value.general = saved
      setAppName(saved.appName)
    })

  const saveLoginType = (loginType: LoginType) =>
    save('loginType', tl('O tipo de login foi salvo.'), tl('Não foi possível salvar o tipo de login.'), async () => {
      await deps.updateLoginSettings.execute(loginType, settings.value?.login.backgroundImageUrl ?? null)
      if (settings.value) settings.value.login.loginType = loginType
    })

  const saveBackground = (loginType: LoginType, imageUrl: string | null) =>
    save('background', tl('A imagem de fundo do login foi salva.'), tl('Não foi possível salvar a imagem de fundo.'), async () => {
      await deps.updateLoginSettings.execute(loginType, imageUrl)
      if (settings.value) settings.value.login.backgroundImageUrl = imageUrl?.trim() || null
    })

  const saveSecurity = (data: SecuritySettings) =>
    save('security', tl('As regras de segurança foram salvas.'), tl('Não foi possível salvar as regras de segurança.'), async () => {
      const saved = await deps.updateSecuritySettings.execute(data)
      if (settings.value) settings.value.login.security = saved
    })

  /** `id` nulo cria um novo provedor; caso contrário, atualiza. A lista é recarregada em seguida. */
  const saveProvider = (id: string | null, data: SsoProviderInput) =>
    save('provider', tr(id ? 'settings.ssoUpdatedMsg' : 'settings.ssoCreatedMsg', { name: data.name.trim() }), tl('Não foi possível salvar o provedor de SSO.'), async () => {
      await deps.saveSsoProvider.execute(id, data)
      await reloadSilently()
    })

  const removeProvider = (id: string) =>
    save('provider', tl('O provedor de SSO foi excluído.'), tl('Não foi possível excluir o provedor de SSO.'), async () => {
      await deps.deleteSsoProvider.execute(id)
      await reloadSilently()
    })

  async function reloadSilently() {
    settings.value = await deps.getSettings.execute()
  }

  return { settings, loading, loadError, saving, error, notice, load, saveGeneral, saveLoginType, saveBackground, saveSecurity, saveProvider, removeProvider }
}
