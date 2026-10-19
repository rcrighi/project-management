import { computed, ref } from 'vue'
import {
  ALL_CATEGORIES, coverage, type GroupTestResult, type NotificationCategory, type NotificationGroup, type NotificationGroupInput, type NotificationLogEntry,
} from '@/domain/projectNotifications/ProjectNotifications'
import type { Container } from '@/infrastructure/di/container'
import { translateLiteral as tl } from '../i18n'

type Deps = Pick<Container, 'listNotificationGroups' | 'saveNotificationGroup' | 'deleteNotificationGroup' | 'testNotificationGroup' | 'listNotificationLog'>

export function useProjectNotifications(deps: Deps, projectId: string) {
  const groups = ref<NotificationGroup[]>([])
  const log = ref<NotificationLogEntry[]>([])
  const emailEnabled = ref(true)
  const loading = ref(true)
  const saving = ref(false)
  const error = ref('')
  /** Resultado do último teste, por grupo. */
  const tests = ref<Record<string, GroupTestResult & { pending?: boolean }>>({})

  const message = (e: unknown, fallback: string) => (e instanceof Error ? e.message : fallback)
  const cover = computed(() => coverage(groups.value))
  const uncovered = computed<NotificationCategory[]>(() => ALL_CATEGORIES.filter((c) => cover.value[c] === 0))
  const recipientCount = computed(() => new Set(groups.value.filter((g) => g.active).flatMap((g) => g.members.map((m) => m.email))).size)

  async function loadLog() {
    try { log.value = await deps.listNotificationLog.execute(projectId) } catch { /* informativo */ }
  }

  async function load() {
    loading.value = true
    error.value = ''
    try {
      const data = await deps.listNotificationGroups.execute(projectId)
      groups.value = data.groups
      emailEnabled.value = data.emailEnabled
      void loadLog()
    } catch (e) {
      error.value = message(e, tl('Não foi possível carregar as notificações do projeto.'))
    } finally {
      loading.value = false
    }
  }

  async function refresh() {
    const data = await deps.listNotificationGroups.execute(projectId)
    groups.value = data.groups
    emailEnabled.value = data.emailEnabled
  }

  /** Devolve `true` quando salvou; em erro mantém o formulário aberto com a mensagem. */
  async function save(id: string | null, input: NotificationGroupInput): Promise<boolean> {
    saving.value = true
    error.value = ''
    try {
      await deps.saveNotificationGroup.execute(projectId, id, input)
      await refresh()
      return true
    } catch (e) {
      error.value = message(e, tl('Não foi possível salvar o grupo.'))
      return false
    } finally {
      saving.value = false
    }
  }

  async function remove(group: NotificationGroup): Promise<boolean> {
    saving.value = true
    error.value = ''
    try {
      await deps.deleteNotificationGroup.execute(projectId, group.id)
      await refresh()
      return true
    } catch (e) {
      error.value = message(e, tl('Não foi possível excluir o grupo.'))
      return false
    } finally {
      saving.value = false
    }
  }

  /** Liga/desliga o grupo sem abrir o formulário. */
  const toggleActive = (g: NotificationGroup) => save(g.id, { name: g.name, description: g.description, active: !g.active, categories: g.categories, members: g.members })

  async function test(group: NotificationGroup) {
    tests.value = { ...tests.value, [group.id]: { sent: false, recipients: 0, delivered: 0, failed: 0, message: tl('Enviando...'), pending: true } }
    try {
      tests.value = { ...tests.value, [group.id]: await deps.testNotificationGroup.execute(projectId, group.id) }
      void loadLog()
    } catch (e) {
      tests.value = { ...tests.value, [group.id]: { sent: false, recipients: 0, delivered: 0, failed: 0, message: message(e, tl('Não foi possível enviar o teste.')) } }
    }
  }

  return { groups, log, emailEnabled, loading, saving, error, tests, cover, uncovered, recipientCount, load, save, remove, toggleActive, test, loadLog }
}
