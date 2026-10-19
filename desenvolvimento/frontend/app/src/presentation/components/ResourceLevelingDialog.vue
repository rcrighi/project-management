<script setup lang="ts">
import { useI18n } from '../i18n'
import { computed, onBeforeUnmount, ref, watch } from 'vue'
import { formatCurrency } from '@/domain/resources/Resource'
import type { LevelingReport, PersonLoad, Suggestion } from '@/domain/resources/ResourceLeveling'
import { formatBR } from '@/domain/schedules/dates'
const { tr, trn, tl } = useI18n()

const props = defineProps<{ open: boolean; report: LevelingReport; projectName: string; busy: boolean; error: string }>()
const emit = defineEmits<{ close: []; apply: [suggestions: Suggestion[]] }>()

const view = ref<'current' | 'projected'>('current')
const people = computed<PersonLoad[]>(() => (view.value === 'current' ? props.report.current : props.report.projected))
const overloaded = computed(() => props.report.overloaded)
const hasConflict = computed(() => overloaded.value.length > 0)
const forPerson = (key: string) => props.report.suggestions.filter((s) => s.fromKey === key)
const unresolvedOf = (key: string) => props.report.unresolved.find((u) => u.key === key)
const projectedOver = computed(() => props.report.projected.filter((p) => p.isOverloaded).length)

const weekLabel = (w: string) => `${w.slice(8, 10)}/${w.slice(5, 7)}`
const level = (peak: number) => (peak === 0 ? 'none' : peak <= 100 ? 'ok' : peak <= 150 ? 'warn' : 'bad')
const days = (n: number) => trn('common.workdays', n)
const initials = (name: string) => name.split(/\s+/).filter(Boolean).slice(0, 2).map((p) => p[0]!.toUpperCase()).join('')
const cost = (n: number) => `${n > 0 ? '+' : ''}${formatCurrency(n)}`
const cellTitle = (p: PersonLoad, c: { week: string; peak: number; overDays: number }) =>
  c.peak ? tr('resourceLeveling.cellPeak', { name: p.name, week: weekLabel(c.week), peak: c.peak }) + (c.overDays ? tr('resourceLeveling.cellOver', { days: days(c.overDays) }) : '') : tr('resourceLevelingDialog.nameSemanaDeNLivre', { name: p.name, n: weekLabel(c.week) })

function onKey(e: KeyboardEvent) { if (e.key === 'Escape') emit('close') }
watch(() => props.open, (o) => {
  if (o) window.addEventListener('keydown', onKey)
  else window.removeEventListener('keydown', onKey)
}, { immediate: true })
onBeforeUnmount(() => window.removeEventListener('keydown', onKey))
</script>

<template>
  <Teleport to="body">
    <div v-if="open" class="lv-backdrop" data-test="leveling-dialog" @click.self="emit('close')">
      <div class="lv" role="dialog" aria-modal="true" :aria-label="tr('resourceLevelingDialog.nivelamentoDeRecursos')">
        <header class="lv-head">
          <div>
            <p class="lv-eyebrow">{{ tr('resourceLevelingDialog.nivelamentoDeRecursos') }}</p>
            <h2>{{ projectName }}</h2>
            <p class="lv-sub">{{ tr('resourceLevelingDialog.cadaPessoaCitadaNumaTarefa') }}</p>
          </div>
          <button type="button" class="lv-x" :aria-label="tr('common.fechar')" data-test="leveling-close" @click="emit('close')">
            <svg width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M18 6 6 18" /><path d="M6 6l12 12" /></svg>
          </button>
          <dl class="lv-kpis">
            <div class="kpi" :class="{ 'is-bad': hasConflict }"><dt>{{ tr('resourceLevelingDialog.pessoasSobrecarregadas') }}</dt><dd data-test="kpi-overloaded">{{ overloaded.length }}<small> / {{ report.current.length }}</small></dd></div>
            <div class="kpi"><dt>{{ tr('resourceLevelingDialog.picoDeAlocacao') }}</dt><dd data-test="kpi-peak">{{ report.peak }}%</dd></div>
            <div class="kpi"><dt>{{ tr('resourceLevelingDialog.diasUteisEmSobrecarga') }}</dt><dd data-test="kpi-days">{{ report.totalOverDays }}</dd></div>
            <div class="kpi"><dt>{{ tr('resourceLevelingDialog.tarefasEmConflito') }}</dt><dd data-test="kpi-tasks">{{ report.tasksInConflict }}</dd></div>
          </dl>
        </header>

        <div class="lv-bar">
          <div class="seg" role="group" :aria-label="tr('resourceLevelingDialog.situacaoExibidaNoMapaDe')">
            <button type="button" class="seg-btn" :class="{ 'is-on': view === 'current' }" data-test="view-current" @click="view = 'current'">{{ tr('resourceLevelingDialog.situacaoAtual') }}</button>
            <button type="button" class="seg-btn" :class="{ 'is-on': view === 'projected' }" :disabled="!report.suggestions.length" data-test="view-projected" @click="view = 'projected'">{{ tr('resourceLevelingDialog.aposRedistribuicao') }}</button>
          </div>
          <span class="legend" aria-hidden="true">
            <i class="sw sw--none" />{{ tr('resourceLevelingDialog.livre') }} <i class="sw sw--ok" />{{ tr('resourceLevelingDialog.ate100') }} <i class="sw sw--warn" />{{ tr('resourceLevelingDialog.ate150') }} <i class="sw sw--bad" />{{ tr('resourceLevelingDialog.acima') }}
          </span>
          <span class="lv-grow" />
          <button v-if="report.suggestions.length" type="button" class="lv-apply" :disabled="busy" data-test="apply-all" @click="emit('apply', report.suggestions)">
            {{ busy ? tl('Aplicando...') : tr('resourceLevelingDialog.aplicarTodasLength', { length: report.suggestions.length }) }}
          </button>
        </div>

        <div class="lv-body">
          <p v-if="error" class="lv-err" role="alert" data-test="leveling-error">{{ error }}</p>
          <p v-if="!report.weeks.length" class="lv-empty" data-test="leveling-empty">{{ tr('resourceLevelingDialog.vinculeRecursosAsTarefasDo') }}</p>

          <template v-else>
            <section class="panel" :aria-label="tr('resourceLevelingDialog.mapaDeCargaPorSemana')">
              <h3>{{ tr('resourceLevelingDialog.mapaDeCarga') }} <small>{{ tr('resourceLevelingDialog.picoDeAlocacaoEmCada') }}</small></h3>
              <div class="heat-scroll">
                <table class="heat" data-test="heatmap">
                  <thead>
                    <tr><th class="who">{{ tr('resourceLevelingDialog.pessoa') }}</th><th v-for="w in report.weeks" :key="w" class="wk">{{ weekLabel(w) }}</th></tr>
                  </thead>
                  <tbody>
                    <tr v-for="p in people" :key="p.key" data-test="heat-row" :class="{ 'is-over': p.isOverloaded }">
                      <th class="who" scope="row">
                        <span class="avatar" :class="{ 'is-over': p.isOverloaded }">{{ initials(p.name) }}</span>
                        <span class="who-name"><strong>{{ p.name }}</strong><small>{{ p.role || (p.registered ? tl('Sem função') : tl('Não cadastrado')) }}</small></span>
                      </th>
                      <td v-for="c in p.cells" :key="c.week" class="cell">
                        <span class="chip" :class="`chip--${level(c.peak)}`" :title="cellTitle(p, c)">{{ c.peak ? `${c.peak}%` : '' }}</span>
                      </td>
                    </tr>
                  </tbody>
                </table>
              </div>
            </section>

            <section v-if="!hasConflict" class="ok-card" data-test="no-overload">
              <svg width="28" height="28" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.2" stroke-linecap="round" stroke-linejoin="round"><path d="M20 6 9 17l-5-5" /></svg>
              <div><strong>{{ tr('resourceLevelingDialog.ninguemEstaAcimaDaCapacidade') }}</strong><p>{{ tr('resourceLevelingDialog.todasAsPessoasTemNo') }}</p></div>
            </section>

            <section v-else class="people" :aria-label="tr('resourceLevelingDialog.sobrecargasDetectadas')">
              <h3>{{ tr('resourceLevelingDialog.sobrecargasDetectadas') }} <small>{{ overloaded.length }} {{ overloaded.length === 1 ? 'pessoa' : 'pessoas' }}<template v-if="report.suggestions.length"> · {{ projectedOver === 0 ? tl('todas resolvidas com a redistribuição') : tr('resourceLevelingDialog.projectedoverRestanteSAposA', { projectedOver }) }}</template></small></h3>

              <article v-for="p in overloaded" :key="p.key" class="card" data-test="overload-card">
                <header class="card-head">
                  <span class="avatar is-over">{{ initials(p.name) }}</span>
                  <div class="card-who"><strong>{{ p.name }}</strong><small>{{ p.role || (p.registered ? tl('Sem função') : tl('Não cadastrado')) }}</small></div>
                  <span class="badge badge--bad" data-test="person-peak">{{ tr('resourceLevelingDialog.picoPeak', { peak: p.peak }) }}</span>
                  <span class="badge">{{ tr('resourceLevelingDialog.nAcima', { n: days(p.overDays) }) }}</span>
                </header>
                <ul class="periods">
                  <li v-for="per in p.periods" :key="per.start" data-test="period">{{ formatBR(per.start) }}<template v-if="per.finish !== per.start"> → {{ formatBR(per.finish) }}</template> · {{ per.peak }}%</li>
                </ul>

                <ul v-if="forPerson(p.key).length" class="sugs">
                  <li v-for="s in forPerson(p.key)" :key="s.id" class="sug" data-test="suggestion">
                    <div class="sug-main">
                      <strong>{{ s.taskName }} <span class="sug-id">#{{ s.rowNumber }}</span></strong>
                      <span class="move">
                        <span class="who-tag">{{ s.from }}</span>
                        <svg width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.4" stroke-linecap="round" stroke-linejoin="round"><path d="M5 12h14" /><path d="m13 6 6 6-6 6" /></svg>
                        <span class="who-tag who-tag--to" data-test="suggestion-to">{{ s.to }}</span>
                      </span>
                      <span class="sug-info">
                        {{ tr('resourceLevelingDialog.nN2N3AliviaN4', { n: formatBR(s.start), n2: formatBR(s.finish), n3: days(s.workdays), n4: days(s.relievedDays) }) }}
                        <template v-if="s.toRole"> · {{ s.toRole }}<b v-if="s.sameRole"> {{ tr('resourceLevelingDialog.mesmaFuncao') }}</b></template>
                        {{ tr('resourceLevelingDialog.toFicaComTargetpeakafter', { to: s.to, targetPeakAfter: s.targetPeakAfter }) }}
                        <template v-if="Math.abs(s.costDelta) >= 0.5"> {{ tr('resourceLevelingDialog.custoN', { n: cost(s.costDelta) }) }}</template>
                      </span>
                    </div>
                    <button type="button" class="lv-btn" :disabled="busy" data-test="apply-one" @click="emit('apply', [s])">{{ tr('resourceLevelingDialog.aplicar') }}</button>
                  </li>
                </ul>

                <p v-if="unresolvedOf(p.key)" class="warn" data-test="unresolved">
                  <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.2" stroke-linecap="round" stroke-linejoin="round"><path d="M12 9v4" /><path d="M12 17h.01" /><path d="M10.3 3.9 1.8 18a2 2 0 0 0 1.7 3h17a2 2 0 0 0 1.7-3L13.7 3.9a2 2 0 0 0-3.4 0Z" /></svg>
                  <span>{{ tr('resourceLevelingDialog.semRecursoLivreParaAbsorver', { n: days(unresolvedOf(p.key)!.remainingDays) }) }}</span>
                </p>
              </article>
            </section>
          </template>
        </div>
      </div>
    </div>
  </Teleport>
</template>

<style scoped>
.lv-backdrop { position: fixed; inset: 0; z-index: 70; display: flex; align-items: center; justify-content: center; padding: 1rem; background-color: #15151599; backdrop-filter: blur(4px); }
.lv { display: flex; flex-direction: column; width: min(78rem, 100%); max-height: 92vh; overflow: hidden; background: var(--c-canvas); border-radius: 18px; box-shadow: var(--shadow-lg); }
.lv-head { position: relative; display: grid; gap: 1rem; padding: 1.25rem 1.5rem 1.1rem; color: #fff; background: linear-gradient(135deg, #151515 0%, var(--c-shell-sidebar) 55%, #8a52a3 140%); }
.lv-eyebrow { margin: 0; font-size: var(--fs-xs); font-weight: 800; letter-spacing: 0.12em; text-transform: uppercase; color: #d9b8ea; }
.lv-head h2 { margin: 0.1rem 0 0.2rem; font-size: 1.5rem; font-weight: 800; letter-spacing: -0.02em; }
.lv-sub { margin: 0; max-width: 46rem; font-size: var(--fs-sm); color: #e5dce8; }
.lv-x { position: absolute; top: 1rem; right: 1rem; display: grid; place-items: center; width: 2.1rem; height: 2.1rem; color: #fff; cursor: pointer; background: #ffffff1f; border: none; border-radius: 50%; }
.lv-x:hover { background: #ffffff38; }
.lv-kpis { display: flex; flex-wrap: wrap; gap: 0.6rem; margin: 0; }
.kpi { min-width: 9rem; padding: 0.55rem 0.9rem; background: #ffffff14; border: 1px solid #ffffff22; border-radius: var(--radius-md); }
.kpi dt { font-size: var(--fs-xs); color: #d9cfdc; }
.kpi dd { margin: 0; font-size: 1.3rem; font-weight: 800; }
.kpi dd small { font-size: var(--fs-sm); font-weight: 600; color: #d9cfdc; }
.kpi.is-bad { background: #c9473f55; border-color: #f4a39c88; }

.lv-bar { display: flex; flex-wrap: wrap; align-items: center; gap: 0.75rem; padding: 0.7rem 1.5rem; background: var(--c-surface); border-bottom: 1px solid var(--c-border); }
.lv-grow { flex: 1; }
.seg { display: inline-flex; overflow: hidden; border: 1px solid var(--c-border-strong); border-radius: var(--radius-pill); }
.seg-btn { padding: 0.35rem 0.9rem; font: inherit; font-size: var(--fs-sm); font-weight: 600; color: var(--c-text-muted); cursor: pointer; background: var(--c-surface); border: none; }
.seg-btn.is-on { color: #fff; background: var(--c-primary); }
.seg-btn:disabled { cursor: not-allowed; opacity: 0.5; }
.legend { display: inline-flex; align-items: center; gap: 0.35rem; font-size: var(--fs-xs); color: var(--c-text-muted); }
.sw { display: inline-block; width: 0.8rem; height: 0.8rem; margin-left: 0.4rem; border-radius: 4px; }
.sw--none { background: var(--c-surface-3); }
.sw--ok { background: #b9d4be; }
.sw--warn { background: #f2c27b; }
.sw--bad { background: var(--c-danger-solid); }
.lv-apply { padding: 0.45rem 1.1rem; font: inherit; font-size: var(--fs-sm); font-weight: 700; color: #fff; cursor: pointer; background: linear-gradient(135deg, #8a52a3, #6e3f75); border: none; border-radius: var(--radius-pill); box-shadow: var(--shadow-sm); }
.lv-apply:hover:not(:disabled) { box-shadow: var(--shadow-md); }
.lv-apply:disabled, .lv-btn:disabled { cursor: progress; opacity: 0.6; }

.lv-body { display: grid; gap: 1.1rem; padding: 1.25rem 1.5rem 1.5rem; overflow: auto; }
.lv-err { margin: 0; padding: 0.55rem 0.9rem; font-size: var(--fs-sm); font-weight: 600; color: var(--c-danger); background: var(--c-danger-bg); border: 1px solid var(--c-danger-border); border-radius: var(--radius-sm); }
.lv-empty { padding: 3rem 0; text-align: center; color: var(--c-text-muted); }
h3 { margin: 0 0 0.7rem; font-size: var(--fs-body); font-weight: 800; color: var(--c-ink); }
h3 small { margin-left: 0.5rem; font-size: var(--fs-xs); font-weight: 600; color: var(--c-text-muted); }

.panel { padding: 1rem; background: var(--c-surface); border: 1px solid var(--c-border); border-radius: var(--radius-lg); box-shadow: var(--shadow-sm); }
.heat-scroll { overflow-x: auto; }
.heat { width: 100%; border-collapse: separate; border-spacing: 3px; font-variant-numeric: tabular-nums; }
.heat th, .heat td { padding: 0; }
.wk { min-width: 3rem; font-size: 0.68rem; font-weight: 700; text-align: center; color: var(--c-text-muted); }
.who { position: sticky; left: 0; z-index: 1; min-width: 12rem; padding-right: 0.5rem !important; text-align: left; background: var(--c-surface); }
.heat tbody .who { display: table-cell; font-weight: 400; }
.who .avatar { display: inline-grid; vertical-align: middle; margin-right: 0.55rem; }
.who-name { display: inline-grid; vertical-align: middle; }
.who-name strong, .card-who strong { color: var(--c-ink); font-size: var(--fs-sm); }
.who-name small, .card-who small { font-size: var(--fs-xs); color: var(--c-text-muted); }
.avatar { display: grid; flex: none; place-items: center; width: 2rem; height: 2rem; font-size: 0.72rem; font-weight: 800; color: #fff; background: #8daa91; border-radius: 10px; }
.avatar.is-over { background: linear-gradient(135deg, #ee7b6f, #c9473f); }
.chip { display: grid; place-items: center; height: 2rem; font-size: 0.68rem; font-weight: 800; border-radius: 6px; }
.chip--none { background: var(--c-surface-3); }
.chip--ok { color: var(--t-ok-fg); background: #b9d4be; }
.chip--warn { color: #6b4300; background: #f2c27b; }
.chip--bad { color: #fff; background: var(--c-danger-solid); }

.ok-card { display: flex; align-items: center; gap: 0.9rem; padding: 1rem 1.2rem; color: var(--t-ok-fg); background: var(--c-success-bg); border-radius: var(--radius-lg); }
.ok-card p { margin: 0.1rem 0 0; font-size: var(--fs-sm); }

.card { display: grid; gap: 0.7rem; margin-bottom: 0.8rem; padding: 1rem; background: linear-gradient(180deg, #fff, #fff8f7); border: 1px solid var(--c-border); border-left: 5px solid var(--c-danger-solid); border-radius: var(--radius-lg); box-shadow: var(--shadow-sm); }
.card-head { display: flex; flex-wrap: wrap; align-items: center; gap: 0.6rem; }
.card-who { display: grid; flex: 1; min-width: 8rem; }
.badge { padding: 0.15rem 0.6rem; font-size: var(--fs-xs); font-weight: 700; color: var(--c-text-muted); background: var(--c-surface-3); border-radius: var(--radius-pill); }
.badge--bad { color: #fff; background: var(--c-danger-solid); }
.periods { display: flex; flex-wrap: wrap; gap: 0.4rem; margin: 0; padding: 0; list-style: none; }
.periods li { padding: 0.15rem 0.6rem; font-size: var(--fs-xs); font-weight: 600; color: var(--t-bad-fg); background: var(--c-danger-bg); border-radius: var(--radius-pill); }

.sugs { display: grid; gap: 0.5rem; margin: 0; padding: 0; list-style: none; }
.sug { display: flex; flex-wrap: wrap; align-items: center; gap: 0.75rem; padding: 0.7rem 0.9rem; background: var(--c-surface); border: 1px solid var(--c-border); border-radius: var(--radius-md); }
.sug:hover { border-color: var(--c-primary-200); background: var(--c-primary-50); }
.sug-main { display: grid; flex: 1; gap: 0.25rem; min-width: 16rem; }
.sug-main strong { color: var(--c-ink); }
.sug-id { font-size: var(--fs-xs); font-weight: 600; color: var(--c-text-faint); }
.move { display: inline-flex; align-items: center; gap: 0.5rem; color: var(--c-text-faint); }
.who-tag { padding: 0.1rem 0.65rem; font-size: var(--fs-sm); font-weight: 700; color: var(--t-bad-fg); background: var(--c-danger-bg); border-radius: var(--radius-pill); }
.who-tag--to { color: var(--t-ok-fg); background: var(--c-success-bg); }
.sug-info { font-size: var(--fs-xs); color: var(--c-text-muted); }
.sug-info b { color: var(--c-success); }
.lv-btn { padding: 0.4rem 1rem; font: inherit; font-size: var(--fs-sm); font-weight: 700; color: var(--c-primary); cursor: pointer; background: var(--c-surface); border: 1px solid var(--c-primary-200); border-radius: var(--radius-pill); }
.lv-btn:hover:not(:disabled) { color: #fff; background: var(--c-primary); border-color: var(--c-primary); }
.warn { display: flex; align-items: flex-start; gap: 0.5rem; margin: 0; padding: 0.6rem 0.8rem; font-size: var(--fs-sm); color: var(--t-warn-fg); background: var(--t-warn-bg); border-radius: var(--radius-md); }
.warn svg { flex: none; margin-top: 0.1rem; }

.seg-btn:focus-visible, .lv-apply:focus-visible, .lv-btn:focus-visible, .lv-x:focus-visible { outline: none; box-shadow: var(--ring); }
@media (max-width: 640px) {
  .lv-backdrop { padding: 0; }
  .lv { max-height: 100vh; height: 100%; border-radius: 0; }
  .lv-head, .lv-bar, .lv-body { padding-inline: 1rem; }
  .who { min-width: 9rem; }
}
</style>
