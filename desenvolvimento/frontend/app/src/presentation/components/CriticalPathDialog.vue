<script setup lang="ts">
import { useI18n } from '../i18n'
import { computed, onBeforeUnmount, ref, watch } from 'vue'
import { finishVariance, formatVariance, summarize } from '@/domain/schedules/Baseline'
import { buildCriticalPhases, overviewOf, type CriticalPhase } from '@/domain/schedules/CriticalPhases'
import { formatBR } from '@/domain/schedules/dates'
import type { Schedule, ScheduleTask } from '@/domain/schedules/Schedule'
import { formatDuration, formatPredecessors } from '@/domain/schedules/ScheduleRules'
const { tr, trn, tl } = useI18n()

const props = defineProps<{ open: boolean; schedule: Schedule | null; highlighted: boolean }>()
const emit = defineEmits<{ close: []; select: [taskId: string]; highlight: [on: boolean] }>()

const phases = computed(() => buildCriticalPhases(props.schedule?.tasks ?? []))
const overview = computed(() => overviewOf(phases.value))
const baseline = computed(() => (props.schedule?.hasBaseline ? summarize(props.schedule) : null))

const expanded = ref(new Set<string>())
const onlyCritical = ref(true)
const toggle = (id: string) => {
  const next = new Set(expanded.value)
  if (!next.delete(id)) next.add(id)
  expanded.value = next
}
const expandAll = (on: boolean) => { expanded.value = new Set(on ? phases.value.map((p) => p.id) : []) }
const allExpanded = computed(() => phases.value.length > 0 && phases.value.every((p) => expanded.value.has(p.id)))

const shown = (p: CriticalPhase): ScheduleTask[] => (onlyCritical.value ? p.critical : p.tasks)
const preds = (t: ScheduleTask) => formatPredecessors(t.predecessors ?? [])
const openImpacts = (t: ScheduleTask) => (t.impacts ?? []).filter((i) => !i.resolved).length
const days = (n: number) => trn('common.workdays', n)
const badge = (p: CriticalPhase) => (p.isCritical ? tr('criticalPathDialog.lengthDeLength2Criticas', { length: p.critical.length, length2: p.tasks.length }) : tr('criticalPathDialog.folgaDeN', { n: days(p.minSlack) }))

function onKey(e: KeyboardEvent) { if (e.key === 'Escape') emit('close') }
watch(() => props.open, (o) => {
  if (o) window.addEventListener('keydown', onKey)
  else window.removeEventListener('keydown', onKey)
}, { immediate: true })
onBeforeUnmount(() => window.removeEventListener('keydown', onKey))
</script>

<template>
  <Teleport to="body">
    <div v-if="open && schedule" class="cp-backdrop" data-test="critical-dialog" @click.self="emit('close')">
      <div class="cp" role="dialog" aria-modal="true" :aria-label="tr('criticalPathDialog.caminhoCriticoPorFase')">
        <header class="cp-head">
          <div class="cp-title">
            <p class="cp-eyebrow">{{ tr('criticalPathDialog.caminhoCritico') }}</p>
            <h2>{{ schedule.projectName }}</h2>
            <p class="cp-sub">{{ tr('criticalPathDialog.tarefasSemFolgaSeUma') }}</p>
          </div>
          <button type="button" class="cp-x" :aria-label="tr('common.fechar')" data-test="critical-close" @click="emit('close')">
            <svg width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M18 6 6 18" /><path d="M6 6l12 12" /></svg>
          </button>
          <dl class="cp-kpis">
            <div class="kpi"><dt>{{ tr('criticalPathDialog.fasesCriticas') }}</dt><dd data-test="kpi-phases">{{ overview.criticalPhases }}<small> / {{ overview.phases }}</small></dd></div>
            <div class="kpi"><dt>{{ tr('criticalPathDialog.tarefasCriticas') }}</dt><dd data-test="kpi-tasks">{{ overview.criticalTasks }}<small> / {{ overview.tasks }}</small></dd></div>
            <div class="kpi"><dt>{{ tr('criticalPathDialog.terminoPrevisto') }}</dt><dd>{{ formatBR(overview.finish) || '—' }}</dd></div>
            <div v-if="baseline" class="kpi" :class="{ 'is-bad': (baseline.finishVariance ?? 0) > 0 }">
              <dt>{{ tr('criticalPathDialog.terminoVsBaseline') }}</dt><dd data-test="kpi-variance">{{ formatVariance(baseline.finishVariance) }}</dd>
            </div>
          </dl>
        </header>

        <div class="cp-bar">
          <div class="seg" role="group" :aria-label="tr('criticalPathDialog.tarefasExibidasAoExpandir')">
            <button type="button" class="seg-btn" :class="{ 'is-on': onlyCritical }" data-test="filter-critical" @click="onlyCritical = true">{{ tr('criticalPathDialog.soCriticas') }}</button>
            <button type="button" class="seg-btn" :class="{ 'is-on': !onlyCritical }" data-test="filter-all" @click="onlyCritical = false">{{ tr('criticalPathDialog.todasAsTarefas') }}</button>
          </div>
          <button type="button" class="cp-link" data-test="expand-phases" @click="expandAll(!allExpanded)">{{ allExpanded ? tl('Recolher todas') : tl('Expandir todas') }}</button>
          <span class="cp-grow" />
          <button type="button" class="cp-btn" :class="{ 'is-on': highlighted }" data-test="highlight-gantt" :aria-pressed="highlighted" @click="emit('highlight', !highlighted)">
            {{ highlighted ? tl('Destaque no Gantt ligado') : tl('Destacar no Gantt') }}
          </button>
        </div>

        <div class="cp-body">
          <p v-if="!phases.length" class="cp-empty" data-test="critical-empty">{{ tr('criticalPathDialog.adicioneTarefasAoCronogramaPara') }}</p>
          <ol v-else class="flow">
            <template v-for="(p, i) in phases" :key="p.id">
              <li class="block" :class="{ 'is-critical': p.isCritical, 'is-open': expanded.has(p.id) }" data-test="phase">
                <button type="button" class="block-head" :aria-expanded="expanded.has(p.id)" data-test="phase-toggle" @click="toggle(p.id)">
                  <span class="block-no">{{ i + 1 }}</span>
                  <span class="block-name">
                    <strong>{{ p.name }}</strong>
                    <small>{{ formatBR(p.start) }} → {{ formatBR(p.finish) }}</small>
                  </span>
                  <svg class="chev" width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.4" stroke-linecap="round" stroke-linejoin="round"><path d="m6 9 6 6 6-6" /></svg>
                </button>
                <div class="block-meta">
                  <span class="pill" :class="p.isCritical ? 'pill--crit' : 'pill--ok'" data-test="phase-badge">{{ badge(p) }}</span>
                  <span v-if="p.isCritical" class="pill pill--soft">{{ tr('criticalPathDialog.nNoCaminho', { n: days(p.criticalDays) }) }}</span>
                  <span v-if="p.lateCritical" class="pill pill--late" :title="tr('criticalPathDialog.criticasComTerminoAposA')">{{ tr('criticalPathDialog.latecriticalAtrasadaS', { lateCritical: p.lateCritical }) }}</span>
                  <span v-if="p.atRisk" class="pill pill--risk" :title="tr('criticalPathDialog.criticasComImpactoEmAberto')">{{ tr('criticalPathDialog.atriskComImpacto', { atRisk: p.atRisk }) }}</span>
                </div>
                <div class="prog" role="progressbar" :aria-valuenow="p.percentComplete" aria-valuemin="0" aria-valuemax="100">
                  <i :style="{ width: `${p.percentComplete}%` }" /><span>{{ p.percentComplete }}%</span>
                </div>

                <ol v-if="expanded.has(p.id)" class="steps" data-test="phase-tasks">
                  <li v-if="!shown(p).length" class="steps-empty">{{ tr('criticalPathDialog.nenhumaTarefaCriticaNestaFase') }}</li>
                  <li v-for="t in shown(p)" :key="t.id" class="step" :class="{ 'is-critical': t.isCritical }" data-test="phase-task">
                    <span class="dot" />
                    <button type="button" class="step-main" :title="tl('Ver no cronograma')" @click="emit('select', t.id)">
                      <span class="step-top">
                        <strong>{{ t.name }}</strong>
                        <span class="step-id">#{{ t.rowNumber }}</span>
                        <span v-if="t.isMilestone" class="tag">{{ tr('criticalPathDialog.marco') }}</span>
                        <span v-if="t.isCritical" class="tag tag--crit">{{ tr('criticalPathDialog.critica') }}</span>
                        <span v-else class="tag tag--ok">{{ tr('criticalPathDialog.folgaSlackdaysD', { slackDays: t.slackDays }) }}</span>
                        <span v-if="openImpacts(t)" class="tag tag--risk">{{ tr('criticalPathDialog.nImpactoS', { n: openImpacts(t) }) }}</span>
                      </span>
                      <span class="step-info">
                        {{ formatBR(t.start) }} → {{ formatBR(t.finish) }} · {{ formatDuration(t.durationDays) }} · {{ t.percentComplete }}%
                        <template v-if="t.resourceNames"> · {{ t.resourceNames }}</template>
                        <template v-if="preds(t)">{{ ' ' + tr('criticalPathDialog.dependeDeN', { n: preds(t) }) }}</template>
                        <template v-if="finishVariance(t)"> · <b :class="{ late: (finishVariance(t) ?? 0) > 0 }">{{ tr('criticalPathDialog.nVsBaseline', { n: formatVariance(finishVariance(t)) }) }}</b></template>
                      </span>
                    </button>
                  </li>
                </ol>
              </li>
              <li v-if="i < phases.length - 1" class="link" aria-hidden="true">
                <svg width="22" height="22" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.4" stroke-linecap="round" stroke-linejoin="round"><path d="M5 12h14" /><path d="m13 6 6 6-6 6" /></svg>
              </li>
            </template>
          </ol>
        </div>
      </div>
    </div>
  </Teleport>
</template>

<style scoped>
.cp-backdrop { position: fixed; inset: 0; z-index: 70; display: flex; align-items: center; justify-content: center; padding: 1rem; background-color: #15151599; backdrop-filter: blur(4px); }
.cp { display: flex; flex-direction: column; width: min(78rem, 100%); max-height: 92vh; overflow: hidden; background: var(--c-canvas); border-radius: 18px; box-shadow: var(--shadow-lg); }
.cp-head { position: relative; display: grid; gap: 1rem; padding: 1.25rem 1.5rem 1.1rem; color: #fff; background: linear-gradient(135deg, #151515 0%, var(--c-shell-sidebar) 55%, #8a2f2a 140%); }
.cp-eyebrow { margin: 0; font-size: var(--fs-xs); font-weight: 800; letter-spacing: 0.12em; text-transform: uppercase; color: #f4a39c; }
.cp-title h2 { margin: 0.1rem 0 0.2rem; font-size: 1.5rem; font-weight: 800; letter-spacing: -0.02em; }
.cp-sub { margin: 0; max-width: 46rem; font-size: var(--fs-sm); color: #e5dce8; }
.cp-x { position: absolute; top: 1rem; right: 1rem; display: grid; place-items: center; width: 2.1rem; height: 2.1rem; color: #fff; cursor: pointer; background: #ffffff1f; border: none; border-radius: 50%; }
.cp-x:hover { background: #ffffff38; }
.cp-kpis { display: flex; flex-wrap: wrap; gap: 0.6rem; margin: 0; }
.kpi { min-width: 8.5rem; padding: 0.55rem 0.9rem; background: #ffffff14; border: 1px solid #ffffff22; border-radius: var(--radius-md); }
.kpi dt { font-size: var(--fs-xs); color: #d9cfdc; }
.kpi dd { margin: 0; font-size: 1.3rem; font-weight: 800; }
.kpi dd small { font-size: var(--fs-sm); font-weight: 600; color: #d9cfdc; }
.kpi.is-bad { background: #c9473f55; border-color: #f4a39c88; }

.cp-bar { display: flex; flex-wrap: wrap; align-items: center; gap: 0.75rem; padding: 0.7rem 1.5rem; background: var(--c-surface); border-bottom: 1px solid var(--c-border); }
.cp-grow { flex: 1; }
.seg { display: inline-flex; overflow: hidden; border: 1px solid var(--c-border-strong); border-radius: var(--radius-pill); }
.seg-btn { padding: 0.35rem 0.9rem; font: inherit; font-size: var(--fs-sm); font-weight: 600; color: var(--c-text-muted); cursor: pointer; background: var(--c-surface); border: none; }
.seg-btn.is-on { color: #fff; background: var(--c-primary); }
.cp-link { font: inherit; font-size: var(--fs-sm); font-weight: 700; color: var(--c-primary); cursor: pointer; background: none; border: none; }
.cp-link:hover { text-decoration: underline; }
.cp-btn { padding: 0.4rem 0.95rem; font: inherit; font-size: var(--fs-sm); font-weight: 700; color: var(--t-bad-fg); cursor: pointer; background: var(--c-surface); border: 1px solid var(--t-bad-bd); border-radius: var(--radius-pill); }
.cp-btn.is-on { color: #fff; background: var(--c-danger-solid); border-color: var(--c-danger-solid); }

.cp-body { padding: 1.25rem 1.5rem 1.5rem; overflow: auto; }
.cp-empty { padding: 3rem 0; text-align: center; color: var(--c-text-muted); }
.flow { display: flex; flex-wrap: wrap; align-items: flex-start; gap: 0.5rem; margin: 0; padding: 0; list-style: none; }
.link { display: grid; place-items: center; align-self: flex-start; height: 4.6rem; color: var(--c-text-faint); }

.block { flex: 1 1 17rem; max-width: 24rem; display: grid; gap: 0.6rem; padding: 0.9rem; background: var(--c-surface); border: 1px solid var(--c-border); border-left: 5px solid #b9d4be; border-radius: var(--radius-lg); box-shadow: var(--shadow-sm); transition: box-shadow 0.15s, transform 0.15s; }
.block:hover { box-shadow: var(--shadow-md); }
.block.is-critical { border-left-color: var(--c-danger-solid); background: linear-gradient(180deg, #fff, #fff8f7); }
.block.is-open { flex-basis: 100%; max-width: none; }
.block-head { display: flex; align-items: center; gap: 0.7rem; padding: 0; font: inherit; text-align: left; color: inherit; cursor: pointer; background: none; border: none; }
.block-no { display: grid; flex: none; place-items: center; width: 2rem; height: 2rem; font-weight: 800; color: #fff; background: #8daa91; border-radius: 10px; }
.is-critical .block-no { background: linear-gradient(135deg, #ee7b6f, #c9473f); }
.block-name { display: grid; flex: 1; min-width: 0; }
.block-name strong { overflow: hidden; font-size: var(--fs-body); color: var(--c-ink); text-overflow: ellipsis; white-space: nowrap; }
.block-name small { color: var(--c-text-muted); font-size: var(--fs-xs); }
.chev { flex: none; color: var(--c-text-muted); transition: transform 0.15s; }
.is-open .chev { transform: rotate(180deg); }
.block-meta { display: flex; flex-wrap: wrap; gap: 0.3rem; }
.pill { padding: 0.15rem 0.6rem; font-size: var(--fs-xs); font-weight: 700; border-radius: var(--radius-pill); }
.pill--crit { color: #fff; background: var(--c-danger-solid); }
.pill--ok { color: var(--t-ok-fg); background: var(--c-success-bg); }
.pill--soft { color: var(--c-text-muted); background: var(--c-surface-3); }
.pill--late { color: var(--t-bad-fg); background: var(--c-danger-bg); }
.pill--risk { color: var(--t-warn-fg); background: var(--t-warn-bg); }
.prog { position: relative; height: 0.9rem; overflow: hidden; background: var(--c-surface-3); border-radius: var(--radius-pill); }
.prog i { display: block; height: 100%; background: linear-gradient(90deg, #8a52a3, #6e3f75); border-radius: inherit; }
.prog span { position: absolute; inset: 0; display: grid; place-items: center; font-size: 0.65rem; font-weight: 800; color: var(--c-ink); mix-blend-mode: normal; }

.steps { position: relative; display: grid; gap: 0.4rem; margin: 0.3rem 0 0; padding: 0 0 0 1.1rem; list-style: none; }
.steps::before { content: ''; position: absolute; top: 0.6rem; bottom: 0.6rem; left: 0.3rem; width: 2px; background: var(--c-border-strong); }
.steps-empty { padding: 0.5rem 0; font-size: var(--fs-sm); color: var(--c-text-muted); }
.step { position: relative; }
.dot { position: absolute; top: 0.95rem; left: -1.1rem; width: 0.7rem; height: 0.7rem; background: #b9d4be; border: 2px solid #fff; border-radius: 50%; box-shadow: 0 0 0 1px var(--c-border-strong); }
.step.is-critical .dot { background: var(--c-danger-solid); box-shadow: 0 0 0 1px var(--c-danger-solid); }
.step-main { display: grid; gap: 0.2rem; width: 100%; padding: 0.55rem 0.8rem; font: inherit; text-align: left; color: inherit; cursor: pointer; background: var(--c-surface-2); border: 1px solid var(--c-border); border-radius: var(--radius-md); }
.step-main:hover { border-color: var(--c-primary-200); background: var(--c-primary-50); }
.step.is-critical .step-main { background: #fff5f4; border-color: var(--c-danger-border); }
.step-top { display: flex; flex-wrap: wrap; align-items: center; gap: 0.4rem; }
.step-top strong { color: var(--c-ink); }
.step-id { font-size: var(--fs-xs); color: var(--c-text-faint); }
.tag { padding: 0.05rem 0.5rem; font-size: 0.68rem; font-weight: 800; color: var(--c-text-muted); background: var(--c-surface-3); border-radius: var(--radius-pill); }
.tag--crit { color: #fff; background: var(--c-danger-solid); }
.tag--ok { color: var(--t-ok-fg); background: var(--c-success-bg); }
.tag--risk { color: var(--t-warn-fg); background: var(--t-warn-bg); }
.step-info { font-size: var(--fs-xs); color: var(--c-text-muted); }
.step-info b { color: var(--c-success); }
.step-info b.late { color: var(--c-danger); }

.seg-btn:focus-visible, .cp-btn:focus-visible, .cp-link:focus-visible, .block-head:focus-visible, .step-main:focus-visible, .cp-x:focus-visible { outline: none; box-shadow: var(--ring); }
@media (max-width: 640px) {
  .cp-backdrop { padding: 0; }
  .cp { max-height: 100vh; height: 100%; border-radius: 0; }
  .cp-head, .cp-bar, .cp-body { padding-inline: 1rem; }
  .block { max-width: none; flex-basis: 100%; }
  .link { display: none; }
}
</style>
