<script setup lang="ts">
import { locale, useI18n } from '../i18n'
import { computed, ref, watch } from 'vue'
import { MONTHS_SHORT, formatBR, monthLabel, monthStart } from '@/domain/schedules/dates'
import { buildMonthGrid, shiftMonth, toneOf, tasksOnDay, type CalendarTone } from '@/domain/schedules/CalendarLayout'
import type { ScheduleTask } from '@/domain/schedules/Schedule'
const { tr, trn, tl } = useI18n()

const props = defineProps<{ tasks: ScheduleTask[]; today: string; selectedId: string | null; isOff?: (iso: string) => boolean }>()
const emit = defineEmits<{ select: [id: string] }>()

const WEEKDAYS = [tl('Dom'), tl('Seg'), tl('Ter'), tl('Qua'), tl('Qui'), tl('Sex'), tl('Sáb')]
const MAX_LINES = 4

const month = ref(monthStart(props.today))
const day = ref(props.today)
const filter = ref<'all' | 'due' | 'running'>('all')

const grid = computed(() => buildMonthGrid(props.tasks, month.value, props.isOff))
const weeks = computed(() => Array.from({ length: 6 }, (_, i) => grid.value.slice(i * 7, i * 7 + 7)))
const selected = computed(() => tasksOnDay(props.tasks, day.value, props.isOff))
const monthTotals = computed(() => {
  const inMonth = grid.value.filter((d) => d.inMonth)
  return { due: inMonth.reduce((n, d) => n + d.due.length, 0), days: inMonth.filter((d) => d.due.length || d.running.length).length }
})

watch(day, (d) => { if (d.slice(0, 7) !== month.value.slice(0, 7)) month.value = monthStart(d) })

const prev = () => (month.value = shiftMonth(month.value, -1))
const next = () => (month.value = shiftMonth(month.value, 1))
function goToday() { month.value = monthStart(props.today); day.value = props.today }

/** Linhas visíveis na célula: entregas primeiro (destaque), depois execução. */
function lines(d: { due: ScheduleTask[]; running: ScheduleTask[] }) {
  if (filter.value === 'due') return { items: d.due.slice(0, MAX_LINES).map((t) => ({ t, due: true })), more: Math.max(0, d.due.length - MAX_LINES) }
  const running = d.running.map((t) => ({ t, due: false }))
  const pool = filter.value === 'running' ? running : [...d.due.map((t) => ({ t, due: true })), ...running]
  return { items: pool.slice(0, MAX_LINES), more: Math.max(0, pool.length - MAX_LINES) }
}

const TONE_LABEL: Record<CalendarTone, string> = { done: tl('Concluída'), overdue: tl('Atrasada'), active: tl('Em andamento'), pending: 'A iniciar' }
const dayTitle = computed(() => {
  const [y, m, d] = day.value.split('-').map(Number)
  return new Date(Date.UTC(y, m - 1, d)).toLocaleDateString(locale.value, { weekday: 'long', day: 'numeric', month: 'long', timeZone: 'UTC' })
})
const dayNum = (iso: string) => Number(iso.slice(8, 10))
</script>

<template>
  <div class="cal" data-test="calendar">
    <section class="cal-main">
      <header class="cal-head">
        <div class="cal-nav">
          <button type="button" class="nav-btn" :aria-label="tr('scheduleCalendar.mesAnterior')" data-test="cal-prev" @click="prev"><svg width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.4" stroke-linecap="round" stroke-linejoin="round"><path d="M15 6l-6 6 6 6" /></svg></button>
          <h2 class="cal-month" data-test="cal-month">{{ monthLabel(month) }}</h2>
          <button type="button" class="nav-btn" :aria-label="tr('scheduleCalendar.proximoMes')" data-test="cal-next" @click="next"><svg width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.4" stroke-linecap="round" stroke-linejoin="round"><path d="M9 6l6 6-6 6" /></svg></button>
          <button type="button" class="today-btn" data-test="cal-today" @click="goToday">{{ tr('common.hoje') }}</button>
        </div>
        <div class="cal-filters" role="group" :aria-label="tr('scheduleCalendar.exibir')">
          <button type="button" :class="{ on: filter === 'all' }" @click="filter = 'all'">{{ tr('scheduleCalendar.tudo') }}</button>
          <button type="button" :class="{ on: filter === 'due' }" @click="filter = 'due'"><i class="k k--due" />{{ tr('scheduleCalendar.entregas') }}</button>
          <button type="button" :class="{ on: filter === 'running' }" @click="filter = 'running'"><i class="k k--run" />{{ tr('scheduleCalendar.emExecucao') }}</button>
        </div>
        <p class="cal-stat"><b>{{ monthTotals.due }}</b> {{ trn('scheduleCalendar.deliveries', monthTotals.due) }}</p>
      </header>

      <div class="cal-grid" role="grid">
        <div class="cal-dow" role="row"><span v-for="w in WEEKDAYS" :key="w" role="columnheader">{{ w }}</span></div>
        <div v-for="(week, wi) in weeks" :key="wi" class="cal-week" role="row">
          <button
            v-for="d in week" :key="d.date" type="button" role="gridcell" class="cell"
            :class="{ out: !d.inMonth, weekend: d.weekend, today: d.date === today, sel: d.date === day, hasdue: d.due.length > 0 }"
            :data-test="`day-${d.date}`" :aria-label="tr('scheduleCalendar.nLengthEntregasLength2Em', { n: formatBR(d.date), length: d.due.length, length2: d.running.length })" :aria-selected="d.date === day" @click="day = d.date"
          >
            <span class="cell-top">
              <span class="num">{{ dayNum(d.date) }}<template v-if="dayNum(d.date) === 1">{{ ' ' + MONTHS_SHORT[Number(d.date.slice(5, 7)) - 1] }}</template></span>
              <span v-if="d.due.length" class="badge-due" :title="`${d.due.length} entrega(s)`"><svg width="10" height="10" viewBox="0 0 24 24" fill="currentColor"><path d="M5 3v18h2v-7h11l-2-4 2-4H7V3z" /></svg>{{ d.due.length }}</span>
            </span>
            <span class="lines">
              <template v-for="l in lines(d).items" :key="l.t.id + (l.due ? 'd' : 'r')">
                <span class="chip" :class="[l.due ? 'chip--due' : 'chip--run', `tone-${toneOf(l.t, today)}`, { pick: l.t.id === selectedId }]" :title="`${l.t.name} — ${l.due ? tr('scheduleCalendar.dueWord') : tr('scheduleCalendar.runningWord')}`" @click.stop="day = d.date; emit('select', l.t.id)">
                  <svg v-if="l.due" width="9" height="9" viewBox="0 0 24 24" fill="currentColor"><path d="M5 3v18h2v-7h11l-2-4 2-4H7V3z" /></svg>{{ l.t.name }}
                </span>
              </template>
              <span v-if="lines(d).more" class="more">{{ tr('scheduleCalendar.nMais', { n: lines(d).more }) }}</span>
            </span>
          </button>
        </div>
      </div>
    </section>

    <aside class="cal-side" data-test="cal-day-panel">
      <p class="side-kicker">{{ day === today ? tl('Hoje') : formatBR(day) }}</p>
      <h3 class="side-title">{{ dayTitle }}</h3>

      <section class="side-block side-block--due">
        <h4><svg width="14" height="14" viewBox="0 0 24 24" fill="currentColor"><path d="M5 3v18h2v-7h11l-2-4 2-4H7V3z" /></svg>{{ tr('scheduleCalendar.entregasDoDia') }} <span>{{ selected.due.length }}</span></h4>
        <ul v-if="selected.due.length">
          <li v-for="t in selected.due" :key="t.id" :class="{ pick: t.id === selectedId }" :data-test="`due-${t.id}`" @click="emit('select', t.id)">
            <span class="dot" :class="`tone-${toneOf(t, today)}`" />
            <span class="li-main"><b>{{ t.name }}</b><small>{{ t.resourceNames || tl('Sem responsável') }} · {{ TONE_LABEL[toneOf(t, today)] }}</small></span>
            <span class="li-pct">{{ t.percentComplete }}%</span>
          </li>
        </ul>
        <p v-else class="side-empty">{{ tr('scheduleCalendar.nenhumaEntregaNesteDia') }}</p>
      </section>

      <section class="side-block">
        <h4><svg width="14" height="14" viewBox="0 0 24 24" fill="currentColor"><path d="M8 5v14l11-7z" /></svg>{{ tr('scheduleCalendar.emExecucao') }} <span>{{ selected.running.length }}</span></h4>
        <ul v-if="selected.running.length">
          <li v-for="t in selected.running" :key="t.id" :class="{ pick: t.id === selectedId }" @click="emit('select', t.id)">
            <span class="dot" :class="`tone-${toneOf(t, today)}`" />
            <span class="li-main"><b>{{ t.name }}</b><small>{{ formatBR(t.start).slice(0, 5) }} → {{ formatBR(t.finish).slice(0, 5) }} · {{ t.resourceNames || tl('Sem responsável') }}</small></span>
            <span class="li-pct">{{ t.percentComplete }}%</span>
          </li>
        </ul>
        <p v-else class="side-empty">{{ selected.due.length ? tl('Nada além das entregas.') : tl('Nenhuma atividade em execução.') }}</p>
      </section>
    </aside>
  </div>
</template>

<style scoped>
.cal { display: grid; grid-template-columns: minmax(0, 1fr) 21rem; flex: 1; min-height: 0; gap: 0.75rem; }
@media (max-width: 1100px) { .cal { grid-template-columns: 1fr; overflow: auto; } }
.cal-main, .cal-side { display: flex; flex-direction: column; min-height: 0; background: var(--c-surface); border: 1px solid var(--c-border); border-radius: var(--radius-lg); box-shadow: var(--shadow-sm); }
.cal-main { overflow: hidden; }
.cal-head { display: flex; flex-wrap: wrap; align-items: center; gap: 0.75rem 1.25rem; padding: 0.9rem 1.1rem; border-bottom: 1px solid var(--c-border); background: linear-gradient(135deg, var(--c-primary-50), transparent 70%); }
.cal-nav { display: flex; align-items: center; gap: 0.5rem; }
.cal-month { min-width: 11rem; margin: 0; font-size: 1.25rem; font-weight: 800; letter-spacing: -0.02em; text-align: center; color: var(--c-ink); }
.nav-btn { display: inline-flex; align-items: center; justify-content: center; width: 2.1rem; height: 2.1rem; color: var(--c-primary); cursor: pointer; background: var(--c-surface); border: 1px solid var(--c-border-strong); border-radius: 50%; transition: all var(--dur-1) var(--ease); }
.nav-btn:hover { color: #fff; background: var(--c-primary); border-color: var(--c-primary); transform: scale(1.06); }
.today-btn { margin-left: 0.4rem; padding: 0.35rem 0.9rem; font: inherit; font-size: var(--fs-sm); font-weight: 700; color: var(--c-primary); cursor: pointer; background: transparent; border: 1px solid var(--c-primary-200); border-radius: var(--radius-pill); }
.today-btn:hover { background: var(--c-primary-50); }
.cal-filters { display: inline-flex; padding: 3px; margin-left: auto; background: var(--c-surface-3); border-radius: var(--radius-pill); }
.cal-filters button { display: inline-flex; align-items: center; gap: 0.4rem; padding: 0.3rem 0.8rem; font: inherit; font-size: var(--fs-xs); font-weight: 700; color: var(--c-text-muted); cursor: pointer; background: none; border: 0; border-radius: var(--radius-pill); transition: all var(--dur-1) var(--ease); }
.cal-filters button.on { color: var(--c-primary); background: var(--c-surface); box-shadow: var(--shadow-xs); }
.k { width: 0.6rem; height: 0.6rem; border-radius: 3px; }
.k--due { background: linear-gradient(135deg, #8a52a3, #6e3f75); }
.k--run { background: #2e9e6b; }
.cal-stat { margin: 0; font-size: var(--fs-sm); color: var(--c-text-muted); }
.cal-stat b { color: var(--c-primary); }

.cal-grid { display: flex; flex: 1; flex-direction: column; min-height: 0; overflow: auto; }
.cal-dow, .cal-week { display: grid; grid-template-columns: repeat(7, minmax(0, 1fr)); }
.cal-dow span { padding: 0.5rem; font-size: var(--fs-xs); font-weight: 700; letter-spacing: 0.06em; text-align: center; text-transform: uppercase; color: var(--c-text-faint); background: var(--c-surface-2); border-bottom: 1px solid var(--c-border); }
.cal-week { flex: 1; min-height: 6.2rem; }

.cell { position: relative; display: flex; flex-direction: column; gap: 0.25rem; min-width: 0; padding: 0.35rem 0.4rem; font: inherit; color: inherit; text-align: left; cursor: pointer; background: var(--c-surface); border: 0; border-right: 1px solid var(--c-border); border-bottom: 1px solid var(--c-border); transition: background-color var(--dur-1) var(--ease), box-shadow var(--dur-1) var(--ease); }
.cell:nth-child(7n) { border-right: 0; }
.cell.weekend { background: var(--c-surface-2); }
.cell.out { opacity: 0.45; }
.cell:hover { background: var(--c-primary-50); }
.cell:focus-visible { outline: none; box-shadow: inset 0 0 0 2px var(--c-primary); }
.cell.hasdue::after { content: ''; position: absolute; inset: 0 0 auto 0; height: 3px; background: linear-gradient(90deg, #8a52a3, #d6b98c); }
.cell.sel { background: #6e3f7512; box-shadow: inset 0 0 0 2px var(--c-primary); z-index: 1; }
.cell-top { display: flex; align-items: center; justify-content: space-between; }
.num { display: inline-flex; align-items: center; justify-content: center; min-width: 1.6rem; height: 1.6rem; padding: 0 0.3rem; font-size: var(--fs-sm); font-weight: 700; color: var(--c-text); border-radius: var(--radius-pill); }
.cell.today .num { color: #fff; background: linear-gradient(135deg, #8a52a3, var(--c-primary)); box-shadow: 0 4px 10px -2px #6e3f7580; }
.badge-due { display: inline-flex; align-items: center; gap: 0.2rem; padding: 0.05rem 0.4rem; font-size: 0.68rem; font-weight: 800; color: #fff; background: linear-gradient(135deg, #8a52a3, #6e3f75); border-radius: var(--radius-pill); }

.lines { display: flex; flex-direction: column; gap: 3px; min-width: 0; }
.chip { display: flex; align-items: center; gap: 0.25rem; overflow: hidden; padding: 0.1rem 0.4rem; font-size: 0.7rem; font-weight: 600; line-height: 1.35; text-overflow: ellipsis; white-space: nowrap; border-radius: 5px; transition: transform var(--dur-1) var(--ease); }
.chip:hover { transform: translateX(2px); }
.chip.pick { box-shadow: 0 0 0 2px var(--c-ink); }
.chip--run { --tc: #2e9e6b; color: var(--c-text); background: color-mix(in srgb, var(--tc) 13%, transparent); border-left: 3px solid var(--tc); }
.chip--due { --tc: #6e3f75; color: #fff; background: linear-gradient(135deg, color-mix(in srgb, var(--tc) 80%, #fff), var(--tc)); box-shadow: 0 3px 8px -3px color-mix(in srgb, var(--tc) 70%, transparent); }
.tone-done { --tc: #8d8782; }
.tone-overdue { --tc: #c9302c; }
.tone-active { --tc: #2e9e6b; }
.tone-pending { --tc: #5b7fd1; }
.chip--due.tone-active { --tc: #6e3f75; }
.chip--due.tone-pending { --tc: #8a52a3; }
.chip--due.tone-done { --tc: #7d8f82; }
.chip--due.tone-done { text-decoration: line-through; text-decoration-thickness: 1px; }
.more { padding-left: 0.3rem; font-size: 0.68rem; font-weight: 700; color: var(--c-text-faint); }

/* Painel do dia */
.cal-side { padding: 1.1rem 1.1rem 1.25rem; overflow: auto; }
.side-kicker { margin: 0; font-size: var(--fs-xs); font-weight: 800; letter-spacing: 0.08em; text-transform: uppercase; color: var(--c-primary); }
.side-title { margin: 0.1rem 0 1rem; font-size: 1.15rem; font-weight: 800; text-transform: capitalize; letter-spacing: -0.01em; color: var(--c-ink); }
.side-block { margin-bottom: 1rem; padding: 0.8rem; background: var(--c-surface-2); border: 1px solid var(--c-border); border-radius: var(--radius-md); }
.side-block--due { background: linear-gradient(160deg, #6e3f7518, #d6b98c1f); border-color: var(--c-primary-200); }
.side-block h4 { display: flex; align-items: center; gap: 0.45rem; margin: 0 0 0.5rem; font-size: var(--fs-sm); font-weight: 700; color: var(--c-primary); }
.side-block h4 span { margin-left: auto; padding: 0 0.5rem; font-size: var(--fs-xs); color: var(--c-text-muted); background: var(--c-surface); border-radius: var(--radius-pill); }
.side-block ul { display: flex; flex-direction: column; gap: 0.3rem; margin: 0; padding: 0; list-style: none; }
.side-block li { display: flex; align-items: center; gap: 0.6rem; padding: 0.5rem 0.55rem; cursor: pointer; background: var(--c-surface); border: 1px solid var(--c-border); border-radius: var(--radius-sm); transition: all var(--dur-1) var(--ease); }
.side-block li:hover { border-color: var(--c-primary-200); transform: translateX(2px); }
.side-block li.pick { border-color: var(--c-primary); box-shadow: var(--ring); }
.dot { flex: none; width: 0.6rem; height: 0.6rem; background: var(--tc, #2e9e6b); border-radius: 50%; }
.li-main { display: flex; flex: 1; flex-direction: column; min-width: 0; }
.li-main b { overflow: hidden; font-size: var(--fs-sm); text-overflow: ellipsis; white-space: nowrap; color: var(--c-ink); }
.li-main small { overflow: hidden; font-size: var(--fs-xs); text-overflow: ellipsis; white-space: nowrap; color: var(--c-text-faint); }
.li-pct { flex: none; font-size: var(--fs-xs); font-weight: 800; color: var(--c-text-muted); }
.side-empty { margin: 0; padding: 0.4rem 0.2rem; font-size: var(--fs-sm); color: var(--c-text-muted); }

/* ---- Responsivo ---- */
@media (max-width: 1100px) { .cal-side { max-height: none; } .cal-main { min-height: 32rem; } }
@media (max-width: 760px) {
  .cal-head { gap: 0.5rem; padding: 0.7rem; }
  .cal-month { min-width: 0; font-size: 1.05rem; }
  .cal-filters { margin-left: 0; width: 100%; justify-content: center; }
  .cal-stat { display: none; }
  .cal-week { min-height: 4.4rem; }
  .cell { padding: 0.2rem; }
  .num { min-width: 1.35rem; height: 1.35rem; font-size: var(--fs-xs); }
  .chip { height: 6px; padding: 0; font-size: 0; border-left-width: 0; border-radius: 3px; }
  .chip svg { display: none; }
  .badge-due { display: none; }
  .more { padding: 0; font-size: 0.6rem; }
  .cal-dow span { padding: 0.35rem 0; font-size: 0.6rem; letter-spacing: 0; }
}
</style>
