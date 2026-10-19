import { computed, onBeforeUnmount, ref, watch } from 'vue'
import {
  isDirty, normalizeCategories, toInput, type ProjectNotificationSettings, type ProjectNotificationSettingsInput, type TaskUpdateReminderResult, type TaskUpdateReport,
} from '@/domain/projectNotifications/ProjectNotificationSettings'
import { ALL_CATEGORIES, type NotificationCategory } from '@/domain/projectNotifications/ProjectNotifications'
import type { Container } from '@/infrastructure/di/container'
import { translateLiteral as tl } from '../i18n'

type Deps = Pick<Container, 'getProjectNotificationSettings' | 'saveProjectNotificationSettings' | 'getNotificationSettings' | 'getTaskUpdates' | 'sendTaskUpdateReminder'>

/** Espera o usuário parar de mexer no ajuste antes de consultar as atividades afetadas. */
const PREVIEW_DELAY_MS = 350

/** Configuração de notificação de um projeto: carrega, edita um rascunho e salva. */
export function useProjectNotificationSettings(deps: Deps, projectId: string) {
  const saved = ref<ProjectNotificationSettings | null>(null)
  const draft = ref<ProjectNotificationSettingsInput>({ emailEnabled: true, categories: [...ALL_CATEGORIES], dueSoonDays: null, staleDays: null, taskUpdateDays: null })
  /** O servidor de e-mail do sistema está ativo? (sem ele nenhum aviso sai, qualquer que seja a configuração do projeto) */
  const systemEmailEnabled = ref<boolean | null>(null)
  const loading = ref(false)
  const saving = ref(false)
  const error = ref('')
  const notice = ref('')

  // Prévia: atividades que ficariam no alerta com o limite escolhido no rascunho.
  const preview = ref<TaskUpdateReport | null>(null)
  const previewLoading = ref(false)
  const previewError = ref('')
  // Envio de teste do lembrete.
  const sending = ref(false)
  const sendResult = ref<TaskUpdateReminderResult | null>(null)
  const sendError = ref('')

  const dirty = computed(() => !!saved.value && isDirty(toInput(saved.value), draft.value))
  const message = (e: unknown, fallback: string) => (e instanceof Error ? e.message : fallback)

  function adopt(s: ProjectNotificationSettings) {
    saved.value = s
    draft.value = toInput(s)
  }

  async function load() {
    loading.value = true
    error.value = ''
    try {
      adopt(await deps.getProjectNotificationSettings.execute(projectId))
    } catch (e) {
      error.value = message(e, tl('Não foi possível carregar a configuração de notificação.'))
    } finally {
      loading.value = false
    }
    // informativo: se falhar, só não mostra o aviso sobre o servidor de e-mail
    try { systemEmailEnabled.value = (await deps.getNotificationSettings.execute()).enabled } catch { systemEmailEnabled.value = null }
  }

  async function save(): Promise<boolean> {
    saving.value = true
    error.value = ''
    notice.value = ''
    try {
      adopt(await deps.saveProjectNotificationSettings.execute(projectId, draft.value))
      notice.value = tl('Configuração salva.')
      return true
    } catch (e) {
      error.value = message(e, tl('Não foi possível salvar a configuração.'))
      return false
    } finally {
      saving.value = false
    }
  }

  function discard() {
    if (saved.value) draft.value = toInput(saved.value)
    error.value = ''
    notice.value = ''
  }

  function toggleCategory(c: NotificationCategory) {
    const has = draft.value.categories.includes(c)
    draft.value = { ...draft.value, categories: normalizeCategories(has ? draft.value.categories.filter((x) => x !== c) : [...draft.value.categories, c]) }
    notice.value = ''
  }

  const setAllCategories = (on: boolean) => { draft.value = { ...draft.value, categories: on ? [...ALL_CATEGORIES] : [] }; notice.value = '' }

  let seq = 0
  async function loadPreview(days: number | null) {
    const mine = ++seq
    previewLoading.value = true
    previewError.value = ''
    try {
      const report = await deps.getTaskUpdates.execute(projectId, days)
      if (mine === seq) preview.value = report
    } catch (e) {
      if (mine === seq) previewError.value = message(e, tl('Não foi possível consultar as atividades.'))
    } finally {
      if (mine === seq) previewLoading.value = false
    }
  }

  // Com o acompanhamento ligado, a prévia acompanha o limite que está sendo editado.
  let timer: ReturnType<typeof setTimeout> | undefined
  watch(() => [draft.value.taskUpdateDays, saved.value !== null] as const, ([days, ready]) => {
    clearTimeout(timer)
    if (!ready || days === null) { seq++; preview.value = null; previewLoading.value = false; return }
    // A primeira consulta (ao abrir ou ligar) é imediata; os ajustes seguintes esperam o usuário parar de clicar.
    timer = setTimeout(() => { void loadPreview(days) }, preview.value ? PREVIEW_DELAY_MS : 0)
  })
  onBeforeUnmount(() => clearTimeout(timer))

  async function sendReminder() {
    sending.value = true
    sendError.value = ''
    sendResult.value = null
    try {
      sendResult.value = await deps.sendTaskUpdateReminder.execute(projectId)
    } catch (e) {
      sendError.value = message(e, tl('Não foi possível enviar o lembrete.'))
    } finally {
      sending.value = false
    }
  }

  return {
    saved, draft, systemEmailEnabled, loading, saving, error, notice, dirty, load, save, discard, toggleCategory, setAllCategories,
    preview, previewLoading, previewError, loadPreview, sending, sendResult, sendError, sendReminder,
  }
}
