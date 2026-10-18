import { onBeforeUnmount, onMounted, ref } from 'vue'
import type { UserNotification, UserNotifications } from '@/domain/mentions/Mention'
import type { Container } from '@/infrastructure/di/container'

type Deps = Pick<Container, 'listMyNotifications' | 'markNotificationRead' | 'markAllNotificationsRead'>

/** Avisos do usuário logado (menções), atualizados de tempos em tempos enquanto a tela está aberta. */
export function useUserNotifications(deps: Deps, intervalMs = 60_000) {
  const items = ref<UserNotification[]>([])
  const unread = ref(0)
  let timer: ReturnType<typeof setInterval> | undefined

  const apply = (r: UserNotifications) => { items.value = r.items; unread.value = r.unread }

  /** Falhas de rede são silenciosas: o sino só deixa de atualizar. */
  async function run(action: () => Promise<UserNotifications>) {
    try { apply(await action()) } catch { /* mantém o que já estava na tela */ }
  }

  const refresh = () => run(() => deps.listMyNotifications.execute())
  const markRead = (id: string) => run(() => deps.markNotificationRead.execute(id))
  const markAllRead = () => run(() => deps.markAllNotificationsRead.execute())

  onMounted(() => {
    void refresh()
    if (intervalMs > 0) timer = setInterval(() => { void refresh() }, intervalMs)
  })
  onBeforeUnmount(() => clearInterval(timer))

  return { items, unread, refresh, markRead, markAllRead }
}
