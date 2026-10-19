<script setup lang="ts">
import { useI18n } from '../i18n'
import { computed } from 'vue'
import {
  ADJUSTMENT_LABELS, SEVERITY_COLORS, SEVERITY_LABELS, reviewProgress, shiftDays,
  type Decision, type ScheduleAdjustment, type ScheduleReview,
} from '@/domain/ai/Assistant'
import { formatBR } from '@/domain/schedules/dates'
const { tr, tl } = useI18n()

const props = defineProps<{ review: ScheduleReview; decisions: Record<string, Decision>; projectId: string | null; model: string; durationMs: number }>()
const emit = defineEmits<{ approve: [a: ScheduleAdjustment]; reject: [a: ScheduleAdjustment]; undo: [a: ScheduleAdjustment] }>()

const progress = computed(() => reviewProgress(props.review, props.decisions))
const status = (a: ScheduleAdjustment) => props.decisions[a.id]?.status ?? 'pending'
const result = (a: ScheduleAdjustment) => props.decisions[a.id]?.result
const effect = (a: ScheduleAdjustment) => {
  const r = result(a)
  const d = shiftDays(r?.projectFinishBefore ?? null, r?.projectFinishAfter ?? null)
  if (!r || d === null) return ''
  return d === 0 ? tl('O término do projeto não mudou.') : tr('scheduleReview.finishMoved', { before: formatBR(r.projectFinishBefore), after: formatBR(r.projectFinishAfter), delta: `${d > 0 ? '+' : ''}${d}` })
}
</script>

<template>
  <section class="rv" data-test="review-panel">
    <header class="rv-head">
      <div>
        <h3>{{ tr('scheduleReviewPanel.revisaoDoCronograma') }}</h3>
        <small>{{ model }} · {{ (durationMs / 1000).toFixed(1) }} s</small>
      </div>
      <div v-if="review.adjustments.length" class="rv-progress" data-test="review-progress" :title="`${progress.applied} aplicados, ${progress.rejected} rejeitados, ${progress.pending} pendentes`">
        <span class="rv-bar"><i class="ok" :style="{ width: `${(progress.applied / progress.total) * 100}%` }" /><i class="no" :style="{ width: `${(progress.rejected / progress.total) * 100}%` }" /></span>
        <b>{{ progress.applied + progress.rejected }}/{{ progress.total }}</b> {{ tr('scheduleReviewPanel.decididos') }}
      </div>
    </header>

    <p v-if="review.summary" class="rv-summary" data-test="review-summary">{{ review.summary }}</p>

    <div class="rv-block">
      <h4>{{ tr('scheduleReviewPanel.riscosIdentificados') }} <span>{{ review.risks.length }}</span></h4>
      <p v-if="!review.risks.length" class="rv-empty">{{ tr('scheduleReviewPanel.nenhumRiscoRelevanteIdentificado') }}</p>
      <ul v-else class="rv-risks">
        <li v-for="(r, i) in review.risks" :key="i" :style="{ '--sc': SEVERITY_COLORS[r.severity] }" data-test="review-risk">
          <span class="rv-sev">{{ SEVERITY_LABELS[r.severity] }}</span>
          <div>
            <b>{{ r.title }}</b>
            <p>{{ r.description }}</p>
            <small v-if="r.evidence"><em>{{ tr('scheduleReviewPanel.evidencia') }}</em> {{ r.evidence }}</small>
            <small v-if="r.rows.length" class="rv-rows">{{ tr('scheduleReviewPanel.tarefasN', { n: r.rows.map((n) => `#${n}`).join(', ') }) }}</small>
          </div>
        </li>
      </ul>
    </div>

    <div class="rv-block">
      <h4>{{ tr('scheduleReviewPanel.ajustesPropostos') }} <span>{{ review.adjustments.length }}</span></h4>
      <p class="rv-note">{{ tr('scheduleReviewPanel.nadaEAlteradoAteVoce') }}</p>
      <p v-if="!review.adjustments.length" class="rv-empty" data-test="review-none">{{ tr('scheduleReviewPanel.nenhumAjusteNecessarioNoMomento') }}</p>

      <ul class="rv-adjs">
        <li v-for="a in review.adjustments" :key="a.id" class="rv-adj" :class="`is-${status(a)}`" data-test="review-adjustment">
          <div class="rv-adj-top">
            <span class="rv-type">{{ ADJUSTMENT_LABELS[a.type] }}</span>
            <b class="rv-title">{{ a.title }}</b>
            <span v-if="status(a) === 'applied'" class="rv-state ok" data-test="adj-applied">{{ tr('scheduleReviewPanel.aplicado') }}</span>
            <span v-else-if="status(a) === 'rejected'" class="rv-state no">{{ tr('scheduleReviewPanel.rejeitado') }}</span>
          </div>

          <p v-if="a.taskName" class="rv-task"><b>#{{ a.taskRow }}</b> {{ a.taskName }}</p>
          <div class="rv-change">
            <span class="from">{{ a.currentText }}</span>
            <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.4" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M5 12h14" /><path d="M13 6l6 6-6 6" /></svg>
            <span class="to">{{ a.proposedText }}</span>
          </div>
          <p class="rv-why">{{ a.rationale }}</p>

          <p v-if="status(a) === 'applied'" class="rv-effect" data-test="adj-effect">{{ effect(a) }}</p>
          <p v-if="status(a) === 'failed'" class="rv-error" role="alert" data-test="adj-error">{{ decisions[a.id]?.error }}</p>

          <div v-if="status(a) === 'pending' || status(a) === 'failed' || status(a) === 'applying'" class="rv-actions">
            <button type="button" class="rv-approve" data-test="adj-approve" :disabled="status(a) === 'applying'" @click="emit('approve', a)">{{ status(a) === 'applying' ? 'Aplicando…' : status(a) === 'failed' ? tl('Tentar novamente') : 'Aprovar e aplicar' }}</button>
            <button type="button" class="rv-reject" data-test="adj-reject" :disabled="status(a) === 'applying'" @click="emit('reject', a)">{{ tr('scheduleReviewPanel.rejeitar') }}</button>
          </div>
          <div v-else-if="status(a) === 'rejected'" class="rv-actions"><button type="button" class="rv-undo" @click="emit('undo', a)">{{ tr('scheduleReviewPanel.desfazerRejeicao') }}</button></div>
        </li>
      </ul>
    </div>

    <footer class="rv-foot">
      <span v-if="review.discarded" class="rv-warn">{{ tr('scheduleReviewPanel.discardedSugestaoOesDaIa', { discarded: review.discarded }) }}</span>
      <RouterLink v-if="progress.applied && projectId" :to="`/projetos/${projectId}/cronograma`" class="rv-link" data-test="review-open-schedule">{{ tr('scheduleReviewPanel.abrirCronograma') }}</RouterLink>
    </footer>
  </section>
</template>

<style scoped>
.rv { overflow: hidden; background: var(--c-surface); border: 1px solid var(--c-border); border-radius: var(--radius-lg); box-shadow: var(--shadow-sm); animation: rv-in 0.3s var(--ease); }
@keyframes rv-in { from { opacity: 0; transform: translateY(8px); } to { opacity: 1; transform: none; } }
.rv-head { display: flex; flex-wrap: wrap; align-items: center; justify-content: space-between; gap: 0.8rem; padding: 0.9rem 1.3rem; background: linear-gradient(135deg, #0e74901a, transparent 80%); border-bottom: 1px solid var(--c-border); }
.rv-head h3 { margin: 0; color: #0e7490; font-size: var(--fs-h2); }
.rv-head small { color: var(--c-text-faint); }
.rv-progress { display: flex; align-items: center; gap: 0.6rem; font-size: var(--fs-sm); color: var(--c-text-muted); }
.rv-bar { display: flex; width: 9rem; height: 0.55rem; overflow: hidden; background: var(--c-surface-3); border-radius: var(--radius-pill); }
.rv-bar i { height: 100%; transition: width 0.4s var(--ease); }
.rv-bar .ok { background: #2e9e6b; } .rv-bar .no { background: #b8b2ab; }
.rv-summary { margin: 0; padding: 1rem 1.3rem 0; font-size: var(--fs-body); line-height: 1.6; }
.rv-block { padding: 1rem 1.3rem; }
.rv-block h4 { display: flex; align-items: center; gap: 0.5rem; margin: 0 0 0.6rem; font-size: var(--fs-sm); font-weight: 800; letter-spacing: 0.06em; text-transform: uppercase; color: var(--c-primary); }
.rv-block h4 span { padding: 0 0.55rem; letter-spacing: 0; color: var(--c-text-muted); background: var(--c-surface-3); border-radius: var(--radius-pill); }
.rv-note { margin: -0.2rem 0 0.8rem; font-size: var(--fs-xs); color: var(--c-text-muted); }
.rv-empty { margin: 0; padding: 0.8rem; font-size: var(--fs-sm); text-align: center; color: var(--c-text-muted); background: var(--c-surface-2); border-radius: var(--radius-md); }
.rv-risks, .rv-adjs { display: flex; flex-direction: column; gap: 0.6rem; margin: 0; padding: 0; list-style: none; }
.rv-risks li { --sc: #e8a013; display: flex; gap: 0.8rem; padding: 0.75rem 0.9rem; background: color-mix(in srgb, var(--sc) 6%, var(--c-surface)); border: 1px solid color-mix(in srgb, var(--sc) 28%, var(--c-border)); border-left: 4px solid var(--sc); border-radius: var(--radius-md); }
.rv-sev { flex: none; align-self: flex-start; padding: 0.1rem 0.6rem; font-size: 0.68rem; font-weight: 800; letter-spacing: 0.05em; text-transform: uppercase; color: #fff; background: var(--sc); border-radius: var(--radius-pill); }
.rv-risks b { color: var(--c-ink); }
.rv-risks p { margin: 0.2rem 0; font-size: var(--fs-sm); color: var(--c-text); }
.rv-risks small { display: block; font-size: var(--fs-xs); color: var(--c-text-muted); }
.rv-rows { color: var(--c-text-faint); }
.rv-adj { padding: 0.9rem 1rem; background: var(--c-surface); border: 1px solid var(--c-border); border-left: 4px solid #0e7490; border-radius: var(--radius-md); box-shadow: var(--shadow-xs); transition: border-color var(--dur-2) var(--ease), background-color var(--dur-2) var(--ease), opacity var(--dur-2) var(--ease); }
.rv-adj.is-applied { background: #2e9e6b0d; border-left-color: #2e9e6b; }
.rv-adj.is-rejected { opacity: 0.6; border-left-color: #b8b2ab; background: var(--c-surface-2); }
.rv-adj.is-failed { border-left-color: #c9302c; }
.rv-adj-top { display: flex; flex-wrap: wrap; align-items: center; gap: 0.5rem; }
.rv-type { padding: 0.05rem 0.6rem; font-size: 0.68rem; font-weight: 800; letter-spacing: 0.04em; text-transform: uppercase; color: #0e7490; background: #0e74901a; border-radius: var(--radius-pill); }
.rv-title { color: var(--c-ink); }
.rv-state { margin-left: auto; font-size: var(--fs-xs); font-weight: 800; }
.rv-state.ok { color: var(--t-ok-fg); } .rv-state.no { color: var(--c-text-muted); }
.rv-task { margin: 0.4rem 0 0; font-size: var(--fs-sm); color: var(--c-text-muted); }
.rv-task b { color: var(--c-primary); }
.rv-change { display: flex; flex-wrap: wrap; align-items: center; gap: 0.5rem; margin: 0.5rem 0; font-size: var(--fs-sm); }
.rv-change .from { padding: 0.2rem 0.65rem; color: var(--c-danger); text-decoration: line-through; text-decoration-color: #c9302c66; background: #c9302c0d; border-radius: var(--radius-sm); }
.rv-change .to { padding: 0.2rem 0.65rem; font-weight: 700; color: var(--t-ok-fg); background: #2e9e6b14; border-radius: var(--radius-sm); }
.rv-change svg { color: var(--c-text-faint); }
.rv-why { margin: 0; font-size: var(--fs-sm); line-height: 1.55; color: var(--c-text); }
.rv-effect { margin: 0.5rem 0 0; font-size: var(--fs-sm); font-weight: 600; color: var(--t-ok-fg); }
.rv-error { margin: 0.5rem 0 0; padding: 0.5rem 0.75rem; font-size: var(--fs-sm); font-weight: 600; color: var(--c-danger); background: var(--c-danger-bg); border: 1px solid var(--c-danger-border); border-radius: var(--radius-md); }
.rv-actions { display: flex; flex-wrap: wrap; gap: 0.5rem; margin-top: 0.75rem; }
.rv-approve { padding: 0.45rem 1.2rem; font: inherit; font-size: var(--fs-sm); font-weight: 700; color: #fff; cursor: pointer; background: linear-gradient(135deg, #14a3c7, #0e7490); border: 0; border-radius: var(--radius-pill); box-shadow: 0 8px 16px -8px #0e7490; transition: all var(--dur-1) var(--ease); }
.rv-approve:hover:not(:disabled) { filter: brightness(1.08); transform: translateY(-1px); }
.rv-approve:disabled, .rv-reject:disabled { opacity: 0.55; cursor: wait; }
.rv-reject, .rv-undo { padding: 0.45rem 1.1rem; font: inherit; font-size: var(--fs-sm); font-weight: 600; color: var(--c-text-muted); cursor: pointer; background: transparent; border: 1px solid var(--c-border-strong); border-radius: var(--radius-pill); transition: all var(--dur-1) var(--ease); }
.rv-reject:hover:not(:disabled), .rv-undo:hover { color: var(--c-danger); border-color: var(--c-danger-border); background: var(--c-danger-bg); }
.rv-foot { display: flex; flex-wrap: wrap; align-items: center; justify-content: space-between; gap: 0.6rem; padding: 0.7rem 1.3rem; background: var(--c-surface-2); border-top: 1px solid var(--c-border); }
.rv-foot:empty { display: none; }
.rv-warn { font-size: var(--fs-xs); color: var(--t-warn-fg); }
.rv-link { margin-left: auto; font-weight: 700; color: #0e7490; text-decoration: none; }
.rv-link:hover { text-decoration: underline; }
@media (prefers-reduced-motion: reduce) { .rv { animation: none; } }
</style>
