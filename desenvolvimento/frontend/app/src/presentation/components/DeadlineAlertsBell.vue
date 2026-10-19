<script setup lang="ts">
import { useI18n } from '../i18n'
import { onBeforeUnmount, onMounted, ref } from 'vue'
import { useRouter } from 'vue-router'
import { alertReason, alertRoute, alertTitle, hasUrgent, type DeadlineAlert } from '@/domain/alerts/Alert'
import { container } from '@/infrastructure/di/container'
import { useDeadlineAlerts } from '../composables/useDeadlineAlerts'
const { tr, tl } = useI18n()

const router = useRouter()
const { alerts, total, failed, refresh } = useDeadlineAlerts(container)
const open = ref(false)
const root = ref<HTMLElement | null>(null)

function toggle() {
  open.value = !open.value
  if (open.value) void refresh()
}

async function go(item: DeadlineAlert) {
  open.value = false
  await router.push(alertRoute(item))
}

const onOutside = (e: MouseEvent) => { if (open.value && root.value && !root.value.contains(e.target as Node)) open.value = false }
const onEscape = (e: KeyboardEvent) => { if (e.key === 'Escape') open.value = false }
onMounted(() => { document.addEventListener('mousedown', onOutside); document.addEventListener('keydown', onEscape) })
onBeforeUnmount(() => { document.removeEventListener('mousedown', onOutside); document.removeEventListener('keydown', onEscape) })

const dateBr = (iso: string) => iso.split('-').reverse().join('/')
</script>

<template>
  <div ref="root" class="da" data-test="alerts-bell">
    <button type="button" class="da-btn" :title="total ? tr('deadlineAlertsBell.totalAlertaSDePrazo', { total }) : tl('Alertas de prazo')" :aria-label="total ? tr('deadlineAlertsBell.alertasDePrazoTotal', { total }) : tl('Alertas de prazo')" :aria-expanded="open" aria-haspopup="true" data-test="alerts-btn" @click="toggle">
      <svg width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><circle cx="12" cy="13" r="8" /><path d="M12 9v4l2 2" /><path d="M5 3 2 6" /><path d="m22 6-3-3" /></svg>
      <span v-if="total" class="da-badge" :class="{ urgent: hasUrgent(alerts) }" data-test="alerts-count">{{ total > 99 ? '99+' : total }}</span>
    </button>

    <div v-if="open" class="da-pop" role="dialog" :aria-label="tr('deadlineAlertsBell.alertasDePrazo')" data-test="alerts-pop">
      <header>
        <b>{{ tr('deadlineAlertsBell.alertasDePrazo') }}</b>
        <small v-if="total" data-test="alerts-summary">{{ tr('deadlineAlertsBell.overdueAtrasadaSDuesoonA', { overdue: alerts.overdue, dueSoon: alerts.dueSoon, stale: alerts.stale }) }}<template v-if="alerts.noUpdate">{{ ' ' + tr('deadlineAlertsBell.noupdateSemAcompanhamento', { noUpdate: alerts.noUpdate }) }}</template></small>
      </header>
      <p v-if="failed" class="da-empty" data-test="alerts-error">{{ tr('deadlineAlertsBell.naoFoiPossivelCarregarOs') }}</p>
      <p v-else-if="!total" class="da-empty" data-test="alerts-empty">{{ tr('deadlineAlertsBell.tudoEmDiaAquiAparecem', { dueSoonDays: alerts.dueSoonDays, staleDays: alerts.staleDays }) }}</p>
      <ul v-else>
        <li v-for="item in alerts.items" :key="`${item.kind}-${item.projectId}-${item.taskId ?? ''}`">
          <button type="button" class="da-item" :class="item.kind" data-test="alerts-item" @click="go(item)">
            <span class="da-dot" aria-hidden="true" />
            <span class="da-text">
              <b>{{ alertTitle(item) }}</b>
              <em data-test="alerts-reason">{{ alertReason(item) }}<template v-if="item.finish">{{ ' ' + tr('deadlineAlertsBell.terminoN', { n: dateBr(item.finish) }) }}</template></em>
              <small v-if="item.taskName">{{ item.projectName }}</small>
            </span>
          </button>
        </li>
      </ul>
    </div>
  </div>
</template>

<style scoped>
.da { position: relative; }
.da-btn { position: relative; display: inline-flex; align-items: center; justify-content: center; width: 2.1rem; height: 2.1rem; color: #fff; cursor: pointer; background: none; border: none; border-radius: var(--radius-sm); transition: background-color var(--dur-1) var(--ease); }
.da-btn:hover { background-color: #ffffff1f; }
.da-badge { position: absolute; top: 0; right: 0; min-width: 1rem; height: 1rem; padding: 0 0.25rem; box-sizing: border-box; font-size: 0.62rem; font-weight: 800; line-height: 1rem; text-align: center; color: #fff; background: var(--c-primary); border-radius: var(--radius-pill); }
.da-badge.urgent { background: var(--c-danger); }
.da-pop { position: absolute; z-index: 60; top: calc(100% + 0.5rem); right: 0; width: min(23rem, calc(100vw - 1.5rem)); max-height: 26rem; overflow-y: auto; color: var(--c-text); background: var(--c-surface); border: 1px solid var(--c-border-strong); border-radius: var(--radius-md); box-shadow: 0 18px 40px -14px #00000066; }
.da-pop header { display: flex; flex-direction: column; gap: 0.1rem; padding: 0.6rem 0.8rem; border-bottom: 1px solid var(--c-border); }
.da-pop header b { font-size: var(--fs-sm); color: var(--c-ink); }
.da-pop header small { font-size: var(--fs-xs); color: var(--c-text-muted); }
.da-pop ul { margin: 0; padding: 0; list-style: none; }
.da-empty { margin: 0; padding: 1.2rem 0.9rem; font-size: var(--fs-sm); text-align: center; color: var(--c-text-muted); }
.da-item { display: flex; gap: 0.6rem; width: 100%; padding: 0.65rem 0.8rem; font: inherit; font-size: var(--fs-sm); text-align: left; color: inherit; cursor: pointer; background: none; border: 0; border-bottom: 1px solid var(--c-border); }
.da-item:hover { background: var(--c-primary-50); }
.da-dot { flex: none; width: 0.5rem; height: 0.5rem; margin-top: 0.4rem; border-radius: 50%; background: var(--c-primary); }
.da-item.TaskOverdue .da-dot, .da-item.ProjectStale .da-dot { background: var(--c-danger); }
.da-item.TaskNoUpdate .da-dot { background: #e8a013; }
.da-text { display: flex; flex-direction: column; gap: 0.15rem; min-width: 0; line-height: 1.4; }
.da-text b { overflow-wrap: anywhere; }
.da-text em { font-style: normal; color: var(--c-text-muted); }
.da-item.TaskOverdue em, .da-item.ProjectStale em { color: var(--c-danger); font-weight: 600; }
.da-item.TaskNoUpdate em { color: var(--t-warn-fg); font-weight: 600; }
.da-text small { font-size: var(--fs-xs); color: var(--c-text-faint); }
</style>
