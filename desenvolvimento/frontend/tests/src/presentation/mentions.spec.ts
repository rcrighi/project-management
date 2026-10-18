import { flushPromises, mount } from '@vue/test-utils'
import { describe, expect, it, vi } from 'vitest'
import { defineComponent, h } from 'vue'
import type { TaskComment } from '@/domain/comments/Comment'
import type { MentionableUser, UserNotifications } from '@/domain/mentions/Mention'
import TaskCommentsPanel from '@/presentation/components/TaskCommentsPanel.vue'
import { useUserNotifications } from '@/presentation/composables/useUserNotifications'

const users: MentionableUser[] = [{ login: 'ana', name: 'Ana Souza', kind: 'User' }, { login: 'joao', name: 'João Lima', kind: 'Member' }]

const comment = (over: Partial<TaskComment> = {}): TaskComment => ({
  id: 'c1', taskId: 't1', kind: 'Note', content: 'Falar com @ana hoje', occurredOn: '2026-10-05', createdAt: '2026-10-05T10:00:00Z', editedAt: null, createdBy: 'admin', ...over,
})

async function type(wrapper: ReturnType<typeof mount>, text: string) {
  const ta = wrapper.get('[data-test="comment-text"]')
  const el = ta.element as HTMLTextAreaElement
  el.value = text
  el.setSelectionRange(text.length, text.length)
  await ta.trigger('input')
}

describe('TaskCommentsPanel — menções', () => {
  it('destaca no histórico apenas quem é usuário conhecido', () => {
    const w = mount(TaskCommentsPanel, { props: { comments: [comment({ content: 'Falar com @ana e @fantasma' })], mentionUsers: users } })
    const marks = w.findAll('[data-test="mention"]')
    expect(marks).toHaveLength(1)
    expect(marks[0]!.text()).toBe('@ana')
  })

  it('sugere usuários ao digitar @ e insere o login escolhido', async () => {
    const w = mount(TaskCommentsPanel, { props: { comments: [], mentionUsers: users } })
    expect(w.find('[data-test="mention-list"]').exists()).toBe(false)

    await type(w, 'Oi @jo')
    const options = w.findAll('[data-test="mention-option"]')
    expect(options).toHaveLength(1)
    expect(options[0]!.text()).toContain('João Lima')

    expect(options[0]!.text()).toContain('e-mail') // signatário de grupo: avisado por e-mail
    await options[0]!.trigger('mousedown')
    expect((w.get('[data-test="comment-text"]').element as HTMLTextAreaElement).value).toBe('Oi @joao ')
    expect(w.find('[data-test="mention-list"]').exists()).toBe(false)
  })

  it('navega com setas e confirma com Enter sem enviar o formulário', async () => {
    const w = mount(TaskCommentsPanel, { props: { comments: [], mentionUsers: users } })
    await type(w, '@')
    expect(w.findAll('[data-test="mention-option"]')).toHaveLength(2)

    const ta = w.get('[data-test="comment-text"]')
    await ta.trigger('keydown', { key: 'ArrowDown' })
    await ta.trigger('keydown', { key: 'Enter' })
    expect((ta.element as HTMLTextAreaElement).value).toBe('@joao ')
    expect(w.emitted('add')).toBeUndefined()
  })

  it('Esc fecha a lista e o texto fica como está', async () => {
    const w = mount(TaskCommentsPanel, { props: { comments: [], mentionUsers: users } })
    await type(w, '@a')
    await w.get('[data-test="comment-text"]').trigger('keydown', { key: 'Escape' })
    expect(w.find('[data-test="mention-list"]').exists()).toBe(false)
  })

  it('sem usuários carregados não abre lista', async () => {
    const w = mount(TaskCommentsPanel, { props: { comments: [] } })
    await type(w, '@a')
    expect(w.find('[data-test="mention-list"]').exists()).toBe(false)
  })
})

describe('useUserNotifications', () => {
  const inbox = (unread: number): UserNotifications => ({
    unread,
    items: [{ id: 'n1', projectId: 'p', taskId: 't', commentId: 'c', actor: 'admin', taskName: 'Tarefa', message: 'oi', createdAt: '2026-10-05T10:00:00Z', read: unread === 0 }],
  })

  function setup(deps: Parameters<typeof useUserNotifications>[0]) {
    let api!: ReturnType<typeof useUserNotifications>
    mount(defineComponent({ setup() { api = useUserNotifications(deps, 0); return () => h('div') } }))
    return api
  }

  it('carrega ao montar e atualiza ao marcar como lido', async () => {
    const deps = {
      listMyNotifications: { execute: vi.fn().mockResolvedValue(inbox(1)) },
      markNotificationRead: { execute: vi.fn().mockResolvedValue(inbox(0)) },
      markAllNotificationsRead: { execute: vi.fn().mockResolvedValue(inbox(0)) },
    } as unknown as Parameters<typeof useUserNotifications>[0]
    const n = setup(deps)
    await flushPromises()
    expect(n.unread.value).toBe(1)

    await n.markRead('n1')
    expect(deps.markNotificationRead.execute).toHaveBeenCalledWith('n1')
    expect(n.unread.value).toBe(0)
  })

  it('falha de rede não derruba nem apaga o que já estava na tela', async () => {
    const list = vi.fn().mockResolvedValueOnce(inbox(2)).mockRejectedValue(new Error('offline'))
    const deps = {
      listMyNotifications: { execute: list },
      markNotificationRead: { execute: vi.fn() },
      markAllNotificationsRead: { execute: vi.fn() },
    } as unknown as Parameters<typeof useUserNotifications>[0]
    const n = setup(deps)
    await flushPromises()
    await n.refresh()
    expect(n.unread.value).toBe(2)
  })
})
