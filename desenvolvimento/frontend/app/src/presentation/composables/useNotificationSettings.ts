import { computed, reactive, ref } from 'vue'
import {
  DEFAULT_NOTIFICATION_SETTINGS, type NotificationSettings, type NotificationSettingsInput, type SmtpPreset, type TestEmailResult,
} from '@/domain/notifications/Notification'
import type { Container } from '@/infrastructure/di/container'
import { translateLiteral as tl } from '../i18n'

type Deps = Pick<Container, 'getNotificationSettings' | 'saveNotificationSettings' | 'sendTestEmail'>

export function useNotificationSettings(deps: Deps) {
  const saved = ref<NotificationSettings>({ ...DEFAULT_NOTIFICATION_SETTINGS })
  const form = reactive<NotificationSettingsInput>({ ...blank() })
  const loading = ref(true)
  const saving = ref(false)
  const testing = ref(false)
  const error = ref('')
  const notice = ref('')
  const testResult = ref<TestEmailResult | null>(null)

  function blank(): NotificationSettingsInput {
    const d = DEFAULT_NOTIFICATION_SETTINGS
    return { enabled: d.enabled, host: d.host, port: d.port, security: d.security, username: d.username, password: '', clearPassword: false, fromName: d.fromName, fromEmail: d.fromEmail }
  }

  function apply(s: NotificationSettings) {
    saved.value = s
    Object.assign(form, { enabled: s.enabled, host: s.host, port: s.port, security: s.security, username: s.username, password: '', clearPassword: false, fromName: s.fromName, fromEmail: s.fromEmail })
  }

  const message = (e: unknown, fallback: string) => (e instanceof Error ? e.message : fallback)

  async function load() {
    loading.value = true
    error.value = ''
    try {
      apply(await deps.getNotificationSettings.execute())
    } catch (e) {
      error.value = message(e, tl('Não foi possível carregar as notificações.'))
    } finally {
      loading.value = false
    }
  }

  async function save(): Promise<boolean> {
    saving.value = true
    error.value = ''
    notice.value = ''
    try {
      apply(await deps.saveNotificationSettings.execute({ ...form }))
      notice.value = tl('Configurações de notificação salvas.')
      return true
    } catch (e) {
      error.value = message(e, tl('Não foi possível salvar as notificações.'))
      return false
    } finally {
      saving.value = false
    }
  }

  async function test(to: string) {
    testing.value = true
    error.value = ''
    notice.value = ''
    testResult.value = null
    try {
      testResult.value = await deps.sendTestEmail.execute({ ...form }, to)
    } catch (e) {
      testResult.value = { sent: false, message: message(e, tl('Não foi possível enviar o e-mail de teste.')) }
    } finally {
      testing.value = false
    }
  }

  function usePreset(p: SmtpPreset) {
    form.host = p.host
    form.port = p.port
    form.security = p.security
    if (p.usernameHint && !form.username) form.username = p.usernameHint
  }

  /** Há alterações ainda não salvas? */
  const dirty = computed(() => {
    const s = saved.value
    return form.enabled !== s.enabled || form.host !== s.host || Number(form.port) !== s.port || form.security !== s.security || form.username !== s.username
      || form.fromName !== s.fromName || form.fromEmail !== s.fromEmail || form.password !== '' || form.clearPassword
  })

  return { saved, form, loading, saving, testing, error, notice, testResult, dirty, load, save, test, usePreset }
}
