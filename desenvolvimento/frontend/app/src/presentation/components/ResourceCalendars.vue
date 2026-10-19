<script setup lang="ts">
import { useI18n } from '../i18n'
import { computed, onMounted, ref } from 'vue'
import { formatBR, monthLabel, monthStart, todayISO } from '@/domain/schedules/dates'
import type { ScheduleTask } from '@/domain/schedules/Schedule'
import type { Resource } from '@/domain/resources/Resource'
import {
  absenceStatus, baseOf, buildMonthGrid, calendarOfResource, eventTypeInfo, findAvailabilityConflicts, initialsOf, monthSummary,
  WEEKDAY_NAMES, WEEKDAY_SHORT, type BaseCalendarInput, type CalendarEvent, type CalendarEventInput, type ProjectCalendar,
} from '@/domain/calendars/ProjectCalendar'
import { container } from '@/infrastructure/di/container'
import { useCalendars } from '../composables/useCalendars'
import BaseCalendarModal from './BaseCalendarModal.vue'
import CalendarEventModal from './CalendarEventModal.vue'
import CalendarMonth from './CalendarMonth.vue'
import ConfirmDialog from './ConfirmDialog.vue'
const { tr, trn, tl } = useI18n()

const props = defineProps<{ projectId: string; resources: Resource[]; tasks: ScheduleTask[] }>()

const cal = useCalendars(container, props.projectId)
const today = todayISO()
const month = ref(monthStart(today))
/** "cal:<id>" para um calendário base; "res:<id>" para a pessoa. */
const selection = ref('')
const eventModal = ref(false)
const eventDate = ref(today)
const editingEvent = ref<CalendarEvent | null>(null)
const deletingEvent = ref<CalendarEvent | null>(null)
/** Calendário de onde o evento será apagado: o próprio ou, nos herdados, o base que a pessoa segue. */
const deletingFrom = ref<ProjectCalendar | null>(null)
const baseModal = ref(false)
const editingBase = ref<ProjectCalendar | null>(null)
const deletingBase = ref<ProjectCalendar | null>(null)
const modalError = ref('')
const newBaseId = ref('')

const bases = computed(() => cal.calendars.value.filter((c) => c.kind === 'Base'))
const defaultBase = computed(() => bases.value.find((c) => c.isDefault) ?? bases.value[0] ?? null)

const person = computed(() => (selection.value.startsWith('res:') ? props.resources.find((r) => r.id === selection.value.slice(4)) ?? null : null))
const current = computed<ProjectCalendar | null>(() => {
  if (person.value) return calendarOfResource(person.value.id, cal.calendars.value)
  return bases.value.find((c) => `cal:${c.id}` === selection.value) ?? null
})
const followed = computed(() => (current.value ? baseOf(current.value, cal.calendars.value) : null))

const cells = computed(() => (current.value ? buildMonthGrid(month.value, current.value, cal.calendars.value) : []))
const summary = computed(() => (current.value ? monthSummary(month.value, current.value, cal.calendars.value) : { workdays: 0, holidays: 0, absences: 0 }))

interface ListedEvent { event: CalendarEvent; inherited: boolean }
const events = computed<ListedEvent[]>(() => {
  const own = current.value?.events.map((event) => ({ event, inherited: false })) ?? []
  const inherited = current.value && followed.value && followed.value.id !== current.value.id ? followed.value.events.map((event) => ({ event, inherited: true })) : []
  const all = [...own, ...inherited].sort((a, b) => a.event.start.localeCompare(b.event.start) || a.event.title.localeCompare(b.event.title))
  return [...all.filter((x) => x.event.end >= today), ...all.filter((x) => x.event.end < today).reverse()]
})
const isPast = (e: CalendarEvent) => e.end < today

const people = computed(() => props.resources.map((r) => {
  const calendar = calendarOfResource(r.id, cal.calendars.value)
  return { resource: r, calendar, status: calendar ? absenceStatus(calendar, today) : null }
}))
const absentToday = computed(() => people.value.filter((p) => p.status?.current).length)

const conflicts = computed(() => {
  const all = findAvailabilityConflicts(props.tasks, props.resources, cal.calendars.value)
  return person.value ? all.filter((c) => c.resourceId === person.value!.id) : all
})
const allConflicts = computed(() => findAvailabilityConflicts(props.tasks, props.resources, cal.calendars.value).length)

const shiftMonth = (n: number) => {
  const d = new Date(`${month.value}T00:00:00Z`)
  d.setUTCMonth(d.getUTCMonth() + n)
  month.value = d.toISOString().slice(0, 7) + '-01'
}
const period = (e: CalendarEvent) => (e.start === e.end ? formatBR(e.start) : `${formatBR(e.start)} – ${formatBR(e.end)}`)
const weekdaysLabel = (days: number[]) => (days.length === 7 ? tl('Todos os dias') : days.map((d) => WEEKDAY_SHORT[d]).join(' · '))
const dayCount = (e: CalendarEvent) => Math.round((Date.parse(e.end) - Date.parse(e.start)) / 86_400_000) + 1
const AVATARS = ['#6e3f75', '#8a5a9a', '#a06a3c', '#5e7a63', '#4f6d8f', '#b3623e']
const avatarColor = (name: string) => AVATARS[[...name].reduce((s, ch) => s + ch.charCodeAt(0), 0) % AVATARS.length]

function selectBase(c: ProjectCalendar) { selection.value = `cal:${c.id}` }
function selectPerson(r: Resource) { selection.value = `res:${r.id}`; newBaseId.value = defaultBase.value?.id ?? '' }

function openEvent(event: CalendarEvent | null, date = today) {
  if (!current.value) return
  editingEvent.value = event
  eventDate.value = date
  modalError.value = ''
  eventModal.value = true
}

async function saveEvent(input: CalendarEventInput) {
  if (!current.value) return
  modalError.value = ''
  const ok = await cal.saveEvent(current.value.id, editingEvent.value?.id ?? null, input)
  if (ok) { eventModal.value = false; month.value = monthStart(input.start) }
  else modalError.value = cal.error.value
}

function askDeleteEvent(x: ListedEvent) {
  deletingEvent.value = x.event
  deletingFrom.value = x.inherited ? followed.value ?? null : current.value ?? null
}

async function confirmDeleteEvent() {
  if (deletingEvent.value && deletingFrom.value) await cal.removeEvent(deletingFrom.value.id, deletingEvent.value.id)
  deletingEvent.value = null
  deletingFrom.value = null
}

function openBase(c: ProjectCalendar | null) { editingBase.value = c; modalError.value = ''; baseModal.value = true }

async function saveBase(input: BaseCalendarInput) {
  modalError.value = ''
  const before = new Set(bases.value.map((b) => b.id))
  const ok = await cal.saveBase(editingBase.value?.id ?? null, input)
  if (!ok) { modalError.value = cal.error.value; return }
  baseModal.value = false
  const created = bases.value.find((b) => !before.has(b.id))
  if (created) selectBase(created)
}

async function confirmDeleteBase() {
  const target = deletingBase.value
  if (target && (await cal.remove(target.id)) !== null && selection.value === `cal:${target.id}` && defaultBase.value) selectBase(defaultBase.value)
  deletingBase.value = null
}

async function createForPerson() {
  if (person.value) await cal.follow(person.value.id, newBaseId.value || null)
}

async function changeBase(event: Event) {
  if (!person.value) return
  await cal.follow(person.value.id, (event.target as HTMLSelectElement).value)
}

onMounted(async () => {
  await cal.load()
  if (defaultBase.value) selectBase(defaultBase.value)
  newBaseId.value = defaultBase.value?.id ?? ''
})
</script>

<template>
  <div class="rc" data-test="calendars-tab">
    <p v-if="cal.error.value && !eventModal && !baseModal" class="rc-msg" role="alert" data-test="calendar-error">{{ cal.error.value }}</p>
    <p v-if="cal.loading.value" class="rc-loading" data-test="calendars-loading">{{ tr('resourceCalendars.carregandoCalendarios') }}</p>

    <template v-else>
      <div class="rc-stats">
        <div class="kpi"><b>{{ bases.length }}</b><span>{{ tr('resourceCalendars.calendariosBase') }}</span></div>
        <div class="kpi"><b>{{ people.filter((p) => p.calendar).length }}<small>/{{ resources.length }}</small></b><span>{{ tr('resourceCalendars.pessoasComCalendario') }}</span></div>
        <div class="kpi" :class="{ 'kpi--warn': absentToday }" data-test="absent-today"><b>{{ absentToday }}</b><span>{{ tr('resourceCalendars.ausentesHoje') }}</span></div>
        <div class="kpi" :class="{ 'kpi--danger': allConflicts }" data-test="conflict-count"><b>{{ allConflicts }}</b><span>{{ tr('resourceCalendars.tarefasAfetadas') }}</span></div>
      </div>

      <div class="rc-grid">
        <aside class="rc-side">
          <section class="side-block">
            <header class="side-head">
              <h3>{{ tr('resourceCalendars.calendariosBase2') }}</h3>
              <button type="button" class="chip-btn" data-test="new-base" @click="openBase(null)">{{ tr('resourceCalendars.novo') }}</button>
            </header>
            <button v-for="b in bases" :key="b.id" type="button" class="side-card" :class="{ 'is-on': selection === `cal:${b.id}` }" data-test="base-item" @click="selectBase(b)">
              <span class="side-ico side-ico--base"><svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><rect x="3" y="4" width="18" height="17" rx="2" /><path d="M16 2v4M8 2v4M3 10h18" /></svg></span>
              <span class="side-main">
                <span class="side-name">{{ b.name }} <em v-if="b.isDefault" class="badge" data-test="default-badge">{{ tr('resourceCalendars.padrao') }}</em></span>
                <span class="side-sub">{{ weekdaysLabel(b.workDays) }} · {{ b.followers }} {{ b.followers === 1 ? 'pessoa' : 'pessoas' }}</span>
              </span>
            </button>
          </section>

          <section class="side-block">
            <header class="side-head"><h3>{{ tr('resourceCalendars.pessoas') }}</h3></header>
            <p v-if="!people.length" class="side-empty" data-test="no-people">{{ tr('resourceCalendars.cadastreRecursosNaAbaRecursos') }}</p>
            <button v-for="p in people" :key="p.resource.id" type="button" class="side-card" :class="{ 'is-on': selection === `res:${p.resource.id}` }" data-test="person-item" @click="selectPerson(p.resource)">
              <span class="avatar" :style="{ backgroundColor: avatarColor(p.resource.name) }">{{ initialsOf(p.resource.name) }}</span>
              <span class="side-main">
                <span class="side-name">{{ p.resource.name }}</span>
                <span v-if="p.status?.current" class="side-sub side-sub--away">{{ tr('resourceCalendars.ausenteAteN', { n: formatBR(p.status.current.end) }) }}</span>
                <span v-else-if="p.status?.next" class="side-sub">{{ tr('resourceCalendars.proximaAusenciaN', { n: formatBR(p.status.next.start) }) }}</span>
                <span v-else-if="p.calendar" class="side-sub">{{ tr('resourceCalendars.segueN', { n: baseOf(p.calendar, cal.calendars.value)?.name ?? '—' }) }}</span>
                <span v-else class="side-sub side-sub--muted">{{ tr('resourceCalendars.semCalendarioIndividual') }}</span>
              </span>
            </button>
          </section>
        </aside>

        <section class="rc-main">
          <!-- Pessoa sem calendário individual -->
          <div v-if="person && !current" class="empty-card" data-test="person-empty">
            <span class="avatar avatar--lg" :style="{ backgroundColor: avatarColor(person.name) }">{{ initialsOf(person.name) }}</span>
            <h3>{{ tr('resourceCalendars.nameAindaNaoTemCalendario', { name: person.name }) }}</h3>
            <p>{{ tr('resourceCalendars.crieOCalendarioIndividualPara') }}</p>
            <label class="follow">
              <span>{{ tr('resourceCalendars.seguirOCalendarioBase') }}</span>
              <select v-model="newBaseId" class="app-field-select" data-test="new-person-base">
                <option v-for="b in bases" :key="b.id" :value="b.id">{{ b.name }}{{ b.isDefault ? tl(' (padrão)') : '' }}</option>
              </select>
            </label>
            <button type="button" class="app-btn app-btn--primary" :disabled="cal.saving.value" data-test="create-person-calendar" @click="createForPerson">{{ tr('resourceCalendars.criarCalendarioIndividual') }}</button>
          </div>

          <template v-else-if="current">
            <header class="detail-head">
              <div class="detail-who">
                <span v-if="person" class="avatar avatar--lg" :style="{ backgroundColor: avatarColor(person.name) }">{{ initialsOf(person.name) }}</span>
                <span v-else class="side-ico side-ico--base side-ico--lg"><svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><rect x="3" y="4" width="18" height="17" rx="2" /><path d="M16 2v4M8 2v4M3 10h18" /></svg></span>
                <div>
                  <h3 class="detail-name" data-test="calendar-title">{{ current.name }} <em v-if="current.isDefault" class="badge">{{ tr('resourceCalendars.padrao') }}</em></h3>
                  <p class="detail-sub">{{ person ? [person.role || tl('Calendário individual'), tr('resourceCalendars.nRegistrosProprios', { n: events.filter((e) => !e.inherited).length })].join(' · ') : trn('resourceCalendars.baseFollowers', current.followers) }}</p>
                </div>
              </div>
              <div class="detail-actions">
                <template v-if="!person">
                  <button type="button" class="app-btn app-btn--outline" data-test="edit-base" @click="openBase(current)">{{ tr('common.editar') }}</button>
                  <button v-if="!current.isDefault" type="button" class="app-btn app-btn--danger" data-test="delete-base" @click="deletingBase = current">{{ tr('common.excluir') }}</button>
                </template>
                <button type="button" class="app-btn app-btn--primary" data-test="add-event" @click="openEvent(null)">{{ person ? tl('Adicionar ausência / feriado') : tl('Adicionar feriado') }}</button>
              </div>
            </header>

            <div v-if="person" class="follow-bar">
              <svg viewBox="0 0 24 24" width="18" height="18" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M10 13a5 5 0 0 0 7.5.5l3-3a5 5 0 0 0-7-7l-1.7 1.7" /><path d="M14 11a5 5 0 0 0-7.5-.5l-3 3a5 5 0 0 0 7 7l1.7-1.7" /></svg>
              <label for="follow-select">{{ tr('resourceCalendars.segueOCalendarioBase') }}</label>
              <select id="follow-select" class="app-field-select follow-select" :value="current.baseCalendarId ?? ''" :disabled="cal.saving.value" data-test="follow-select" @change="changeBase">
                <option v-for="b in bases" :key="b.id" :value="b.id">{{ b.name }}{{ b.isDefault ? tl(' (padrão)') : '' }}</option>
              </select>
              <span v-if="followed" class="follow-days">{{ weekdaysLabel(followed.workDays) }}</span>
            </div>
            <div v-else class="week-bar" data-test="week-bar">
              <span v-for="(d, i) in WEEKDAY_NAMES" :key="d" class="week-day" :class="{ 'is-on': current.workDays.includes(i) }" :title="d">{{ WEEKDAY_SHORT[i][0] }}</span>
              <span class="week-label">{{ weekdaysLabel(current.workDays) }}</span>
            </div>

            <div class="month-bar">
              <div class="month-nav">
                <button type="button" class="nav-btn" :aria-label="tr('resourceCalendars.mesAnterior')" data-test="prev-month" @click="shiftMonth(-1)">‹</button>
                <h4 class="month-title" data-test="month-title">{{ monthLabel(month) }}</h4>
                <button type="button" class="nav-btn" :aria-label="tr('resourceCalendars.proximoMes')" data-test="next-month" @click="shiftMonth(1)">›</button>
                <button type="button" class="chip-btn" data-test="today-btn" @click="month = monthStart(today)">{{ tr('common.hoje') }}</button>
              </div>
              <div class="month-stats" data-test="month-summary">
                <span class="mini mini--work"><b>{{ summary.workdays }}</b> {{ tr('resourceCalendars.diasUteis') }}</span>
                <span class="mini mini--holiday"><b>{{ summary.holidays }}</b> {{ tr('resourceCalendars.feriados') }}</span>
                <span v-if="person" class="mini mini--absence"><b>{{ summary.absences }}</b> {{ tr('resourceCalendars.ausencias') }}</span>
              </div>
            </div>

            <CalendarMonth :cells="cells" :today="today" @pick="(d) => openEvent(null, d)" />

            <ul class="legend">
              <li><i class="dot dot--work" />{{ tr('resourceCalendars.diaUtil') }}</li>
              <li><i class="dot dot--off" />{{ tr('resourceCalendars.foraDaSemanaUtil') }}</li>
              <li><i class="dot dot--holiday" />{{ tr('resourceCalendars.feriadoRecesso') }}</li>
              <li v-if="person"><i class="dot dot--absence" />{{ tr('resourceCalendars.ausencia') }}</li>
            </ul>

            <section class="events">
              <h4>{{ person ? tl('Ausências e feriados') : 'Feriados e recessos' }}</h4>
              <p v-if="!events.length" class="events-empty" data-test="no-events">{{ tr('resourceCalendars.nenhumRegistroCliqueEmUm') }}</p>
              <ul v-else class="ev-list">
                <li v-for="x in events" :key="`${x.inherited}-${x.event.id}`" class="ev-row" :class="{ 'is-past': isPast(x.event) }" data-test="event-row">
                  <span class="ev-tag" :class="`ev--${x.event.type}`">{{ eventTypeInfo(x.event.type).label }}</span>
                  <span class="ev-name">{{ x.event.title }}<em v-if="x.inherited" class="inherit" :title="tr('resourceCalendars.herdadoDeName', { name: followed?.name })">{{ tr('resourceCalendars.herdado') }}</em></span>
                  <span class="ev-period">{{ period(x.event) }} <small>{{ dayCount(x.event) }} {{ dayCount(x.event) === 1 ? 'dia' : 'dias' }}</small></span>
                  <span class="ev-actions">
                    <button v-if="!x.inherited" type="button" class="icon-btn" :title="tr('common.editar')" data-test="edit-event" @click="openEvent(x.event)">
                      <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M12 20h9" /><path d="M16.5 3.5a2.1 2.1 0 0 1 3 3L7 19l-4 1 1-4Z" /></svg>
                    </button>
                    <button type="button" class="icon-btn icon-btn--del" :title="tr('common.excluir')" data-test="delete-event" @click="askDeleteEvent(x)">
                      <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M3 6h18" /><path d="M8 6V4h8v2" /><path d="M19 6l-1 14H6L5 6" /></svg>
                    </button>
                  </span>
                </li>
              </ul>
            </section>
          </template>

          <section v-if="conflicts.length" class="conflicts" data-test="conflicts">
            <h4>
              <svg width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M10.3 3.9 1.8 18a2 2 0 0 0 1.7 3h17a2 2 0 0 0 1.7-3L13.7 3.9a2 2 0 0 0-3.4 0z" /><path d="M12 9v4M12 17h.01" /></svg>
              {{ tr('resourceCalendars.tarefasAfetadasPelosCalendarios') }}
            </h4>
            <ul>
              <li v-for="c in conflicts" :key="`${c.taskId}-${c.resourceId}`" data-test="conflict-row">
                {{ tr('resourceCalendars.tasknameSeEstendePor', { taskName: c.taskName }) }} <b>{{ c.days }}</b> {{ trn('resourceCalendars.daysOff', c.days) }} <b>{{ c.resourceName }}</b>
                <span class="conflict-why">{{ tr('resourceCalendars.reasonDesdeNOTermino', { reason: c.reason, n: formatBR(c.first) }) }}</span>
              </li>
            </ul>
          </section>
        </section>
      </div>
    </template>

    <CalendarEventModal :open="eventModal" :kind="current?.kind ?? 'Base'" :owner="current?.name ?? ''" :event="editingEvent" :date="eventDate" :error="modalError" :saving="cal.saving.value" @close="eventModal = false" @save="saveEvent" />
    <BaseCalendarModal :open="baseModal" :calendar="editingBase" :error="modalError" :saving="cal.saving.value" @close="baseModal = false" @save="saveBase" />
    <ConfirmDialog :open="deletingEvent !== null" :message="tr('resourceCalendars.excluirQuotTitleQuot', { title: deletingEvent?.title })" :detail="deletingFrom && deletingFrom.id !== current?.id ? tr('resourceCalendars.esteRegistroVemDoCalendario', { name: deletingFrom.name }) : undefined" :busy="cal.saving.value" @cancel="deletingEvent = null; deletingFrom = null" @confirm="confirmDeleteEvent" />
    <ConfirmDialog :open="deletingBase !== null" :message="tr('resourceCalendars.excluirOCalendarioQuotName', { name: deletingBase?.name })" detail="Os feriados cadastrados nele serão removidos." :busy="cal.saving.value" @cancel="deletingBase = null" @confirm="confirmDeleteBase" />
  </div>
</template>

<style scoped>
.rc { display: flex; flex-direction: column; gap: 1.25rem; }
.rc-msg { margin: 0; padding: 0.55rem 0.9rem; font-size: var(--fs-sm); font-weight: 600; color: var(--c-danger); background-color: var(--c-danger-bg); border: 1px solid var(--c-danger-border); border-radius: var(--radius-sm); }
.rc-loading { padding: 1.5rem; text-align: center; font-size: var(--fs-sm); color: var(--c-text-faint); }

.rc-stats { display: grid; grid-template-columns: repeat(4, minmax(0, 1fr)); gap: 0.75rem; }
.kpi { display: flex; flex-direction: column; gap: 0.1rem; padding: 0.85rem 1.1rem; background: linear-gradient(160deg, var(--c-surface) 0%, var(--c-surface-2) 100%); border: 1px solid var(--c-border); border-radius: var(--radius-md); }
.kpi b { font-size: 1.6rem; font-weight: 800; line-height: 1.2; letter-spacing: -0.02em; color: var(--c-ink); }
.kpi b small { font-size: 0.95rem; font-weight: 600; color: var(--c-text-faint); }
.kpi span { font-size: var(--fs-xs); font-weight: 600; text-transform: uppercase; letter-spacing: 0.05em; color: var(--c-text-muted); }
.kpi--warn { border-color: var(--t-warn-bd); background: var(--t-warn-bg); }
.kpi--danger { border-color: var(--c-danger-border); background: var(--c-danger-bg); }
.kpi--danger b { color: var(--c-danger); }

.rc-grid { display: grid; grid-template-columns: 19rem minmax(0, 1fr); gap: 1.25rem; align-items: start; }
.rc-side { display: flex; flex-direction: column; gap: 1.1rem; }
.side-block { display: flex; flex-direction: column; gap: 0.45rem; }
.side-head { display: flex; align-items: center; justify-content: space-between; margin-bottom: 0.1rem; }
.side-head h3 { margin: 0; font-size: var(--fs-xs); font-weight: 700; text-transform: uppercase; letter-spacing: 0.08em; color: var(--c-text-muted); }
.side-empty { margin: 0; padding: 0.75rem; font-size: var(--fs-sm); color: var(--c-text-faint); background: var(--c-surface-2); border-radius: var(--radius-sm); }
.side-card { display: flex; align-items: center; gap: 0.7rem; width: 100%; padding: 0.6rem 0.75rem; font: inherit; text-align: left; cursor: pointer; background: var(--c-surface); border: 1px solid var(--c-border); border-radius: var(--radius-md); transition: all var(--dur-2) var(--ease); }
.side-card:hover { border-color: var(--c-primary-200); box-shadow: var(--shadow-sm); transform: translateX(2px); }
.side-card:focus-visible { outline: none; box-shadow: var(--ring); }
.side-card.is-on { background: var(--c-primary-50); border-color: var(--c-primary); box-shadow: inset 3px 0 0 var(--c-primary); }
.side-main { display: flex; flex-direction: column; min-width: 0; }
.side-name { display: flex; align-items: center; gap: 0.4rem; overflow: hidden; font-size: var(--fs-sm); font-weight: 700; text-overflow: ellipsis; white-space: nowrap; color: var(--c-ink); }
.side-sub { overflow: hidden; font-size: 0.74rem; text-overflow: ellipsis; white-space: nowrap; color: var(--c-text-muted); }
.side-sub--muted { color: var(--c-text-faint); font-style: italic; }
.side-sub--away { font-weight: 700; color: var(--c-primary); }
.side-ico { display: inline-grid; flex: none; place-items: center; width: 2.2rem; height: 2.2rem; border-radius: var(--radius-sm); }
.side-ico svg { width: 1.15rem; height: 1.15rem; }
.side-ico--base { color: var(--c-primary); background: var(--c-primary-50); box-shadow: inset 0 0 0 1px var(--c-primary-200); }
.side-ico--lg { width: 3rem; height: 3rem; }
.side-ico--lg svg { width: 1.5rem; height: 1.5rem; }
.avatar { display: inline-grid; flex: none; place-items: center; width: 2.2rem; height: 2.2rem; font-size: 0.75rem; font-weight: 700; color: #fff; border-radius: 50%; }
.avatar--lg { width: 3rem; height: 3rem; font-size: 1rem; }
.badge { padding: 1px 7px; font-size: 0.65rem; font-style: normal; font-weight: 700; text-transform: uppercase; letter-spacing: 0.05em; color: var(--c-primary); background: var(--c-primary-50); border: 1px solid var(--c-primary-200); border-radius: var(--radius-pill); }
.chip-btn { padding: 0.2rem 0.75rem; font: inherit; font-size: var(--fs-xs); font-weight: 700; color: var(--c-primary); cursor: pointer; background: transparent; border: 1px solid var(--c-primary-200); border-radius: var(--radius-pill); transition: all var(--dur-1) var(--ease); }
.chip-btn:hover { background: var(--c-primary-50); border-color: var(--c-primary); }
.chip-btn:focus-visible { outline: none; box-shadow: var(--ring); }

.rc-main { display: flex; flex-direction: column; gap: 1rem; min-width: 0; padding: 1.25rem; background: var(--c-surface); border: 1px solid var(--c-border); border-radius: var(--radius-lg); box-shadow: var(--shadow-sm); }
.detail-head { display: flex; flex-wrap: wrap; align-items: center; justify-content: space-between; gap: 0.75rem; }
.detail-who { display: flex; align-items: center; gap: 0.85rem; }
.detail-name { display: flex; align-items: center; gap: 0.5rem; margin: 0; font-size: 1.2rem; font-weight: 800; letter-spacing: -0.01em; color: var(--c-ink); }
.detail-sub { margin: 0; font-size: var(--fs-sm); color: var(--c-text-muted); }
.detail-actions { display: flex; flex-wrap: wrap; gap: 0.5rem; }
.follow-bar { display: flex; flex-wrap: wrap; align-items: center; gap: 0.6rem; padding: 0.6rem 0.9rem; font-size: var(--fs-sm); color: var(--c-primary); background: var(--c-primary-50); border: 1px solid var(--c-primary-200); border-radius: var(--radius-md); }
.follow-bar label { font-weight: 600; }
.follow-select { width: auto; min-width: 12rem; padding-top: 0.35rem; padding-bottom: 0.35rem; font-size: var(--fs-sm); }
.follow-days { margin-left: auto; font-size: 0.78rem; font-weight: 600; color: var(--c-text-muted); }
.week-bar { display: flex; align-items: center; gap: 0.35rem; }
.week-day { display: inline-grid; place-items: center; width: 1.9rem; height: 1.9rem; font-size: 0.75rem; font-weight: 700; color: var(--c-text-faint); background: var(--c-surface-3); border-radius: 50%; }
.week-day.is-on { color: #fff; background: var(--c-primary); }
.week-label { margin-left: 0.5rem; font-size: var(--fs-sm); color: var(--c-text-muted); }

.month-bar { display: flex; flex-wrap: wrap; align-items: center; justify-content: space-between; gap: 0.6rem; }
.month-nav { display: flex; align-items: center; gap: 0.5rem; }
.month-title { min-width: 11rem; margin: 0; font-size: 1.05rem; font-weight: 800; text-align: center; color: var(--c-ink); }
.nav-btn { display: inline-grid; place-items: center; width: 2rem; height: 2rem; font-size: 1.2rem; line-height: 1; color: var(--c-primary); cursor: pointer; background: var(--c-surface); border: 1px solid var(--c-primary-200); border-radius: 50%; transition: all var(--dur-1) var(--ease); }
.nav-btn:hover { background: var(--c-primary-50); border-color: var(--c-primary); }
.nav-btn:focus-visible { outline: none; box-shadow: var(--ring); }
.month-stats { display: flex; flex-wrap: wrap; gap: 0.4rem; }
.mini { padding: 0.2rem 0.7rem; font-size: var(--fs-xs); font-weight: 600; border-radius: var(--radius-pill); }
.mini b { margin-right: 0.2rem; font-size: var(--fs-sm); }
.mini--work { color: var(--c-success); background: var(--c-success-bg); }
.mini--holiday { color: var(--t-warn-fg); background: var(--t-warn-bg); }
.mini--absence { color: var(--c-primary); background: var(--c-primary-50); }

.legend { display: flex; flex-wrap: wrap; gap: 1rem; margin: 0; padding: 0; font-size: var(--fs-xs); list-style: none; color: var(--c-text-muted); }
.legend li { display: inline-flex; align-items: center; gap: 0.4rem; }
.dot { width: 0.8rem; height: 0.8rem; border: 1px solid var(--c-border-strong); border-radius: 4px; }
.dot--work { background: var(--c-surface); }
.dot--off { background: repeating-linear-gradient(135deg, var(--c-surface-2), var(--c-surface-2) 3px, var(--c-surface-3) 3px, var(--c-surface-3) 4px); }
.dot--holiday { background: #f8dfae; border-color: var(--t-warn-bd); }
.dot--absence { background: var(--c-primary); border-color: var(--c-primary); }

.events h4, .conflicts h4 { display: flex; align-items: center; gap: 0.5rem; margin: 0 0 0.6rem; font-size: var(--fs-sm); font-weight: 700; color: var(--c-ink); }
.events-empty { margin: 0; padding: 1rem; font-size: var(--fs-sm); text-align: center; color: var(--c-text-faint); background: var(--c-surface-2); border: 1px dashed var(--c-border-strong); border-radius: var(--radius-md); }
.ev-list { display: flex; flex-direction: column; gap: 0.4rem; margin: 0; padding: 0; list-style: none; }
.ev-row { display: grid; grid-template-columns: 5.5rem minmax(0, 1fr) auto 4.5rem; align-items: center; gap: 0.75rem; padding: 0.5rem 0.75rem; font-size: var(--fs-sm); background: var(--c-surface); border: 1px solid var(--c-border); border-radius: var(--radius-md); transition: background-color var(--dur-1) var(--ease); }
.ev-row:hover { background: var(--c-surface-2); }
.ev-row.is-past { opacity: 0.55; }
.ev-tag { padding: 2px 0; font-size: 0.7rem; font-weight: 700; text-align: center; border-radius: var(--radius-pill); }
.ev--Holiday { color: var(--t-warn-fg); background-color: #f8dfae; }
.ev--Other { color: #6f5a35; background-color: #ecdfc6; }
.ev--Vacation { color: #fff; background-color: var(--c-primary); }
.ev--Leave { color: #fff; background-color: var(--c-danger-solid); }
.ev--TimeOff { color: #fff; background-color: #6f8f75; }
.ev-name { overflow: hidden; font-weight: 600; text-overflow: ellipsis; white-space: nowrap; color: var(--c-ink); }
.inherit { margin-left: 0.5rem; padding: 0 6px; font-size: 0.65rem; font-style: normal; font-weight: 600; color: var(--c-text-muted); background: var(--c-surface-3); border-radius: var(--radius-pill); }
.ev-period { font-variant-numeric: tabular-nums; color: var(--c-text-muted); white-space: nowrap; }
.ev-period small { margin-left: 0.3rem; color: var(--c-text-faint); }
.ev-actions { display: flex; justify-content: flex-end; gap: 0.25rem; }
.icon-btn { display: inline-grid; place-items: center; width: 1.9rem; height: 1.9rem; color: var(--c-primary); cursor: pointer; background: transparent; border: 1px solid transparent; border-radius: var(--radius-xs); }
.icon-btn:hover { background: var(--c-primary-50); border-color: var(--c-primary-200); }
.icon-btn:focus-visible { outline: none; box-shadow: var(--ring); }
.icon-btn--del { color: var(--c-danger-solid); }
.icon-btn--del:hover { background: var(--c-danger-bg); border-color: var(--c-danger-border); }

.conflicts { padding: 0.9rem 1.1rem; background: var(--t-warn-bg); border: 1px solid var(--t-warn-bd); border-radius: var(--radius-md); }
.conflicts h4 { color: var(--t-warn-fg); }
.conflicts ul { display: flex; flex-direction: column; gap: 0.3rem; margin: 0; padding-left: 1.1rem; font-size: var(--fs-sm); color: var(--c-text); }
.conflict-why { color: var(--c-text-muted); }

.empty-card { display: flex; flex-direction: column; align-items: center; gap: 0.7rem; padding: 2.5rem 1.5rem; text-align: center; }
.empty-card h3 { margin: 0; font-size: 1.15rem; font-weight: 800; color: var(--c-ink); }
.empty-card p { max-width: 30rem; margin: 0; font-size: var(--fs-sm); color: var(--c-text-muted); }
.follow { display: flex; flex-direction: column; gap: 0.3rem; width: min(20rem, 100%); font-size: var(--fs-sm); font-weight: 600; text-align: left; }

@media (max-width: 960px) {
  .rc-grid { grid-template-columns: 1fr; }
  .rc-stats { grid-template-columns: repeat(2, minmax(0, 1fr)); }
}
@media (max-width: 640px) {
  .ev-row { grid-template-columns: 1fr auto; }
  .ev-tag { grid-column: 1; justify-self: start; padding: 2px 10px; }
  .ev-period { grid-column: 1 / -1; }
  .ev-name { grid-column: 1; }
}
</style>
