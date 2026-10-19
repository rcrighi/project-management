<script setup lang="ts">
import { WEEKDAY_SHORT, type MonthCell } from '@/domain/calendars/ProjectCalendar'

defineProps<{ cells: MonthCell[]; today: string }>()
const emit = defineEmits<{ pick: [date: string] }>()
</script>

<template>
  <div class="cm" data-test="calendar-month">
    <div v-for="(d, i) in WEEKDAY_SHORT" :key="d" class="cm-head" :class="{ 'cm-head--we': i === 0 || i === 6 }">{{ d }}</div>
    <button
      v-for="cell in cells" :key="cell.date" type="button" class="cm-cell"
      :class="[`cm-cell--${cell.kind}`, { 'cm-cell--out': !cell.inMonth, 'cm-cell--today': cell.date === today }]"
      :data-test="`day-${cell.date}`" :data-kind="cell.kind" :title="cell.events.map((x) => x.event.title).join(' · ') || undefined"
      @click="emit('pick', cell.date)"
    >
      <span class="cm-num">{{ Number(cell.date.slice(8)) }}</span>
      <span v-for="x in cell.events.slice(0, 2)" :key="x.event.id" class="cm-pill" :class="`ev--${x.event.type}`">{{ x.event.title }}</span>
      <span v-if="cell.events.length > 2" class="cm-more">+{{ cell.events.length - 2 }}</span>
    </button>
  </div>
</template>

<style scoped>
.cm { display: grid; grid-template-columns: repeat(7, minmax(0, 1fr)); gap: 0.35rem; }
.cm-head { padding: 0.25rem 0; font-size: var(--fs-xs); font-weight: 700; text-align: center; text-transform: uppercase; letter-spacing: 0.06em; color: var(--c-text-faint); }
.cm-head--we { color: var(--c-primary-200); }
.cm-cell {
  position: relative; display: flex; flex-direction: column; gap: 2px; min-height: 5.1rem; padding: 0.4rem 0.45rem; overflow: hidden; text-align: left; cursor: pointer;
  font: inherit; color: var(--c-text); background-color: var(--c-surface); border: 1px solid var(--c-border); border-radius: var(--radius-md);
  transition: transform var(--dur-1) var(--ease), box-shadow var(--dur-1) var(--ease), border-color var(--dur-1) var(--ease);
}
.cm-cell:hover { z-index: 1; border-color: var(--c-primary); box-shadow: var(--shadow-md); transform: translateY(-1px); }
.cm-cell:focus-visible { outline: none; box-shadow: var(--ring); }
.cm-cell--out { opacity: 0.38; }
.cm-cell--off { background: repeating-linear-gradient(135deg, var(--c-surface-2), var(--c-surface-2) 6px, var(--c-surface-3) 6px, var(--c-surface-3) 7px); }
.cm-cell--holiday { background-color: var(--t-warn-bg); border-color: var(--t-warn-bd); }
.cm-cell--absence { background-color: var(--c-primary-50); border-color: var(--c-primary-200); }
.cm-cell--today { border-color: var(--c-primary); box-shadow: 0 0 0 2px var(--c-primary); }
.cm-num { font-size: var(--fs-sm); font-weight: 700; font-variant-numeric: tabular-nums; color: var(--c-ink); }
.cm-cell--today .cm-num { display: inline-grid; place-items: center; width: 1.45rem; height: 1.45rem; color: #fff; background: var(--c-primary); border-radius: 50%; }
.cm-pill { display: block; padding: 1px 6px; overflow: hidden; font-size: 0.68rem; font-weight: 600; line-height: 1.35; text-overflow: ellipsis; white-space: nowrap; border-radius: var(--radius-pill); }
.cm-more { font-size: 0.68rem; font-weight: 700; color: var(--c-text-muted); }
.ev--Holiday { color: var(--t-warn-fg); background-color: #f8dfae; }
.ev--Other { color: #6f5a35; background-color: #ecdfc6; }
.ev--Vacation { color: #fff; background-color: var(--c-primary); }
.ev--Leave { color: #fff; background-color: var(--c-danger-solid); }
.ev--TimeOff { color: #fff; background-color: #6f8f75; }
@media (max-width: 640px) { .cm-cell { min-height: 3.6rem; padding: 0.25rem; } .cm-pill { display: none; } }
</style>
