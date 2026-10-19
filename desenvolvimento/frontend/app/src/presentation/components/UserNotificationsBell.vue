<script setup lang="ts">
import { locale, useI18n } from '../i18n'
import { onBeforeUnmount, onMounted, ref } from 'vue'
import { useRouter } from 'vue-router'
import type { UserNotification } from '@/domain/mentions/Mention'
import { container } from '@/infrastructure/di/container'
import { useUserNotifications } from '../composables/useUserNotifications'
const { tr, tl } = useI18n()

const router = useRouter()
const n = useUserNotifications(container)
const open = ref(false)
const root = ref<HTMLElement | null>(null)

function toggle() {
  open.value = !open.value
  if (open.value) void n.refresh()
}

async function go(item: UserNotification) {
  open.value = false
  if (!item.read) void n.markRead(item.id)
  await router.push({ path: `/projetos/${item.projectId}/cronograma`, query: { task: item.taskId } })
}

const onOutside = (e: MouseEvent) => { if (open.value && root.value && !root.value.contains(e.target as Node)) open.value = false }
const onEscape = (e: KeyboardEvent) => { if (e.key === 'Escape') open.value = false }
onMounted(() => { document.addEventListener('mousedown', onOutside); document.addEventListener('keydown', onEscape) })
onBeforeUnmount(() => { document.removeEventListener('mousedown', onOutside); document.removeEventListener('keydown', onEscape) })

const when = (iso: string) => {
  const d = new Date(iso.endsWith('Z') ? iso : `${iso}Z`)
  return `${d.toLocaleDateString(locale.value)} ${d.toLocaleTimeString(locale.value, { hour: '2-digit', minute: '2-digit' })}`
}
</script>

<template>
  <div ref="root" class="nb" data-test="notif-bell">
    <button type="button" class="nb-btn" :title="n.unread.value ? tr('userNotificationsBell.valueAvisoSNovoS', { value: n.unread.value }) : tl('Avisos')" :aria-label="n.unread.value ? tr('userNotificationsBell.avisosValueNaoLidoS', { value: n.unread.value }) : tl('Avisos')" :aria-expanded="open" aria-haspopup="true" data-test="notif-bell-btn" @click="toggle">
      <svg width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M6 8a6 6 0 0 1 12 0c0 7 3 9 3 9H3s3-2 3-9" /><path d="M10.3 21a1.94 1.94 0 0 0 3.4 0" /></svg>
      <span v-if="n.unread.value" class="nb-badge" data-test="notif-unread">{{ n.unread.value > 99 ? '99+' : n.unread.value }}</span>
    </button>

    <div v-if="open" class="nb-pop" role="dialog" :aria-label="tr('userNotificationsBell.avisos')" data-test="notif-pop">
      <header>
        <b>{{ tr('userNotificationsBell.avisos') }}</b>
        <button v-if="n.unread.value" type="button" data-test="notif-read-all" @click="n.markAllRead()">{{ tr('userNotificationsBell.marcarTodosComoLidos') }}</button>
      </header>
      <p v-if="!n.items.value.length" class="nb-empty" data-test="notif-empty">{{ tr('userNotificationsBell.nenhumAvisoPorEnquantoQuando') }}</p>
      <ul v-else>
        <li v-for="item in n.items.value" :key="item.id">
          <button type="button" class="nb-item" :class="{ unread: !item.read }" data-test="notif-item" @click="go(item)">
            <span class="nb-dot" aria-hidden="true" />
            <span class="nb-text">
              <b>{{ item.actor }}</b> {{ tr('userNotificationsBell.mencionouVoceEm') }} <b>{{ item.taskName }}</b>
              <em>{{ item.message }}</em>
              <small>{{ when(item.createdAt) }}</small>
            </span>
          </button>
        </li>
      </ul>
    </div>
  </div>
</template>

<style scoped>
.nb { position: relative; }
.nb-btn { position: relative; display: inline-flex; align-items: center; justify-content: center; width: 2.1rem; height: 2.1rem; color: #fff; cursor: pointer; background: none; border: none; border-radius: var(--radius-sm); transition: background-color var(--dur-1) var(--ease); }
.nb-btn:hover { background-color: #ffffff1f; }
.nb-badge { position: absolute; top: 0; right: 0; min-width: 1rem; height: 1rem; padding: 0 0.25rem; box-sizing: border-box; font-size: 0.62rem; font-weight: 800; line-height: 1rem; text-align: center; color: #fff; background: var(--c-danger); border-radius: var(--radius-pill); }
.nb-pop { position: absolute; z-index: 60; top: calc(100% + 0.5rem); right: 0; width: min(22rem, calc(100vw - 1.5rem)); max-height: 26rem; overflow-y: auto; color: var(--c-text); background: var(--c-surface); border: 1px solid var(--c-border-strong); border-radius: var(--radius-md); box-shadow: 0 18px 40px -14px #00000066; }
.nb-pop header { display: flex; align-items: center; justify-content: space-between; gap: 0.5rem; padding: 0.6rem 0.8rem; border-bottom: 1px solid var(--c-border); }
.nb-pop header b { font-size: var(--fs-sm); color: var(--c-ink); }
.nb-pop header button { padding: 0; font: inherit; font-size: var(--fs-xs); font-weight: 700; color: var(--c-primary); text-decoration: underline; cursor: pointer; background: none; border: 0; }
.nb-pop ul { margin: 0; padding: 0; list-style: none; }
.nb-empty { margin: 0; padding: 1.2rem 0.9rem; font-size: var(--fs-sm); text-align: center; color: var(--c-text-muted); }
.nb-item { display: flex; gap: 0.6rem; width: 100%; padding: 0.65rem 0.8rem; font: inherit; font-size: var(--fs-sm); text-align: left; color: inherit; cursor: pointer; background: none; border: 0; border-bottom: 1px solid var(--c-border); }
.nb-item:hover { background: var(--c-primary-50); }
.nb-item.unread { background: color-mix(in srgb, var(--c-primary-50) 70%, transparent); }
.nb-dot { flex: none; width: 0.5rem; height: 0.5rem; margin-top: 0.4rem; border-radius: 50%; }
.nb-item.unread .nb-dot { background: var(--c-primary); }
.nb-text { display: flex; flex-direction: column; gap: 0.15rem; min-width: 0; line-height: 1.4; }
.nb-text em { font-style: normal; color: var(--c-text-muted); overflow-wrap: anywhere; display: -webkit-box; -webkit-line-clamp: 2; -webkit-box-orient: vertical; overflow: hidden; }
.nb-text small { font-size: var(--fs-xs); color: var(--c-text-faint); }
</style>
