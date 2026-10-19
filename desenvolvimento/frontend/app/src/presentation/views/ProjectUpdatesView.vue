<script setup lang="ts">
import { locale, useI18n } from '../i18n'
import { computed, onMounted, ref } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { AUDIT_ACTION_COLORS, AUDIT_ACTION_LABELS } from '@/domain/audit/Audit'
import { describeEntry, FRESHNESS_COLORS, FRESHNESS_LABELS, FRESHNESS_LIMITS, type Freshness, type ProjectUpdates } from '@/domain/audit/UpdateFreshness'
import { HEALTH_LABELS } from '@/domain/insights/ProjectAnalytics'
import { formatBR, todayISO } from '@/domain/schedules/dates'
import { container } from '@/infrastructure/di/container'
import RepositoryActivityPanel from '../components/RepositoryActivityPanel.vue'
import VulnerabilityPanel from '../components/VulnerabilityPanel.vue'
import AppShell from '../layouts/AppShell.vue'
const { tr, trn, tl } = useI18n()

type Updates = ProjectUpdates & { projectName: string }

const route = useRoute()
const router = useRouter()
const projectId = String(route.params.id)

const data = ref<Updates | null>(null)
const loading = ref(true)
const error = ref('')
const showAll = ref(false)
const repoPanel = ref<InstanceType<typeof RepositoryActivityPanel> | null>(null)
const vulnPanel = ref<InstanceType<typeof VulnerabilityPanel> | null>(null)

async function load() {
  void repoPanel.value?.reload()
  void vulnPanel.value?.reload()
  loading.value = true
  error.value = ''
  try {
    data.value = await container.getProjectUpdates.execute(projectId, todayISO())
  } catch (e) {
    error.value = e instanceof Error ? e.message : tl('Não foi possível carregar as atualizações.')
  } finally {
    loading.value = false
  }
}
onMounted(load)

const goTo = (view: string) => router.push(`/projetos/${projectId}/${view}`)
const color = computed(() => FRESHNESS_COLORS[data.value?.freshness ?? 'unknown'])
const rows = computed(() => (showAll.value ? data.value?.monitored : data.value?.stale) ?? [])

const when = (iso: string) => new Date(iso).toLocaleString(locale.value, { day: '2-digit', month: '2-digit', year: 'numeric', hour: '2-digit', minute: '2-digit' })
const ago = (days: number | null) => (days === null ? tl('sem registro') : days === 0 ? 'hoje' : days === 1 ? tl('há 1 dia') : tr('projectUpdates.haDaysDias', { days }))
const heroValue = computed(() => (data.value?.daysSince ?? null) === null ? '—' : String(data.value!.daysSince))
const heroUnit = computed(() => {
  const d = data.value?.daysSince
  return d === null || d === undefined ? '' : d === 0 ? tl('atualizado hoje') : d === 1 ? tl('dia sem atualização') : tl('dias sem atualização')
})
const meter = computed(() => Math.min(100, ((data.value?.daysSince ?? 0) / FRESHNESS_LIMITS.critical) * 100))
const badge = (f: Freshness) => ({ '--fc': FRESHNESS_COLORS[f] })

</script>

<template>
  <AppShell active-nav="projetos">
    <section class="up" data-test="project-updates">
      <header class="up-head">
        <button type="button" class="app-btn app-btn--outline" data-test="back" @click="router.push('/projetos')">
          <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M19 12H5" /><path d="M12 19l-7-7 7-7" /></svg>{{ tr('common.projetos') }}
        </button>
        <div class="up-title">
          <h1>{{ tr('projectUpdates.atualizacoesDoProjeto') }}</h1>
          <p>{{ data?.projectName ? `${data.projectName} — ` : '' }}{{ tr('projectUpdates.howLong') }}</p>
        </div>
        <nav class="up-nav" :aria-label="tr('common.visualizacao')">
          <button type="button" class="up-nav-btn" data-test="to-schedule" @click="goTo('cronograma')">{{ tr('common.cronograma') }}</button>
          <button type="button" class="up-nav-btn" data-test="to-dashboard" @click="goTo('dashboard')">{{ tr('common.dashboard') }}</button>
        </nav>
        <button type="button" class="app-btn app-btn--outline" data-test="refresh" :disabled="loading" @click="load">{{ tr('projectUpdates.atualizar') }}</button>
      </header>

      <p v-if="error" class="up-msg" role="alert" data-test="error">{{ error }}</p>
      <p v-if="loading && !data" class="up-status" data-test="loading">{{ tr('projectUpdates.analisandoAsAtualizacoes') }}</p>

      <template v-else-if="data">
        <!-- Última atualização + indicador de tempo sem atualização -->
        <section class="up-hero" :style="{ '--hc': color }" data-test="hero">
          <div class="up-clock" :aria-label="`${heroValue} ${heroUnit}`" data-test="idle">
            <strong data-test="idle-days">{{ heroValue }}</strong>
            <span>{{ heroUnit || tl('nenhuma atualização registrada') }}</span>
            <i class="up-meter"><b :style="{ width: `${meter}%` }" /></i>
            <small>{{ tr('projectUpdates.alertaEmStaleDiasCritico', { stale: FRESHNESS_LIMITS.stale, critical: FRESHNESS_LIMITS.critical }) }}</small>
          </div>
          <div class="up-last">
            <span class="up-tag" :style="badge(data.freshness)" data-test="freshness">{{ FRESHNESS_LABELS[data.freshness] }}</span>
            <h2>{{ tr('projectUpdates.ultimaAtualizacao') }}</h2>
            <template v-if="data.last">
              <p class="up-when" data-test="last-when">{{ when(data.last.at) }} <small>({{ ago(data.daysSince) }})</small></p>
              <p class="up-what" data-test="last-what">{{ describeEntry(data.last) }}</p>
              <p class="up-who">{{ tr('projectUpdates.por') }} <b data-test="last-who">{{ data.last.changedBy }}</b></p>
            </template>
            <p v-else class="up-what" data-test="no-updates">{{ tr('projectUpdates.nenhumaAlteracaoFoiRegistradaNeste') }}</p>
          </div>
          <dl class="up-stats">
            <div><dt>{{ tr('projectUpdates.emExecucao') }}</dt><dd data-test="count-progress">{{ data.inProgress }}</dd></div>
            <div><dt>{{ tr('projectUpdates.atrasadas') }}</dt><dd data-test="count-overdue">{{ data.overdue }}</dd></div>
            <div :class="{ 'is-alert': data.stale.length }"><dt>{{ tr('projectUpdates.semAtualizacao') }}</dt><dd data-test="count-stale">{{ data.stale.length }}</dd></div>
          </dl>
        </section>

        <!-- Último envio de código dos repositórios do projeto -->
        <RepositoryActivityPanel ref="repoPanel" :project-id="projectId" always-show />

        <!-- Vulnerabilidades em aberto de cada repositório -->
        <VulnerabilityPanel ref="vulnPanel" :project-id="projectId" />

        <div class="up-grid">
          <!-- Atividades em execução ou atrasadas sem atualização -->
          <section class="up-card" data-test="stale-card">
            <header class="up-card-head">
              <div>
                <h2>{{ tr('projectUpdates.atividadesSemAtualizacao') }}</h2>
                <p>{{ tr('projectUpdates.emExecucaoOuAtrasadasSem', { stale: FRESHNESS_LIMITS.stale }) }}</p>
              </div>
              <label class="up-toggle"><input v-model="showAll" type="checkbox" data-test="show-all" />{{ tr('projectUpdates.mostrarTodasLength', { length: data.monitored.length }) }}</label>
            </header>

            <p v-if="!data.monitored.length" class="up-empty" data-test="no-monitored">{{ tr('projectUpdates.nenhumaAtividadeEmExecucaoOu') }}</p>
            <p v-else-if="!rows.length" class="up-empty up-empty--ok" data-test="all-fresh">{{ tr('projectUpdates.todasAsAtividadesEmExecucao') }}</p>
            <ul v-else class="up-list" data-test="stale-list">
              <li v-for="r in rows" :key="r.insight.task.id" class="up-row" :style="badge(r.freshness)" :data-test="`row-${r.insight.task.rowNumber}`">
                <span class="up-days">
                  <b>{{ r.daysSince === null ? '?' : r.daysSince }}</b>
                  <small>{{ r.daysSince === 1 ? 'dia' : 'dias' }}</small>
                </span>
                <span class="up-info">
                  <b>#{{ r.insight.task.rowNumber }} {{ r.insight.task.name }}</b>
                  <small>
                    {{ r.insight.health === 'overdue' ? tr('projectUpdates.lateBy', { days: trn('common.days', r.insight.daysLate), due: formatBR(r.insight.task.finish) }) : tr('projectUpdates.running', { pct: r.insight.task.percentComplete, due: formatBR(r.insight.task.finish) }) }}
                    <template v-if="r.insight.assignees.length"> · {{ r.insight.assignees.join(', ') }}</template>
                  </small>
                  <small v-if="r.last" class="up-info-last">{{ tr('projectUpdates.ultimaAlteracaoNN2Por', { n: when(r.last.at), n2: AUDIT_ACTION_LABELS[r.last.action], changedBy: r.last.changedBy }) }}</small>
                  <small v-else class="up-info-last">{{ tr('projectUpdates.nenhumaAlteracaoRegistradaParaEsta') }}</small>
                </span>
                <span class="up-state">
                  <span class="up-tag up-tag--sm" :style="badge(r.freshness)">{{ FRESHNESS_LABELS[r.freshness] }}</span>
                  <span class="up-tag up-tag--sm up-tag--plain" :class="{ 'is-late': r.insight.health === 'overdue' }">{{ r.insight.health === 'overdue' ? HEALTH_LABELS.late : tl('Em execução') }}</span>
                </span>
              </li>
            </ul>
          </section>

          <!-- Alterações recentes -->
          <section class="up-card" data-test="recent-card">
            <header class="up-card-head"><div><h2>{{ tr('projectUpdates.alteracoesRecentes') }}</h2><p>{{ tr('projectUpdates.ultimasMudancasFeitasNoProjeto') }}</p></div></header>
            <p v-if="!data.recent.length" class="up-empty">{{ tr('projectUpdates.semAlteracoesRegistradas') }}</p>
            <ol v-else class="up-feed" data-test="recent-list">
              <li v-for="e in data.recent" :key="e.id" :style="{ '--ac': AUDIT_ACTION_COLORS[e.action] }">
                <b>{{ AUDIT_ACTION_LABELS[e.action] }}</b>
                <span>{{ e.taskName }}</span>
                <small>{{ e.changedBy }} · {{ when(e.at) }}</small>
              </li>
            </ol>
          </section>
        </div>
      </template>
    </section>
  </AppShell>
</template>

<style scoped>
.up { display: flex; flex-direction: column; gap: 1.25rem; }
.up-head { display: flex; flex-wrap: wrap; align-items: center; gap: 1rem; }
.up-title { flex: 1 1 18rem; min-width: 0; }
.up-title h1 { margin: 0; font-size: var(--fs-xl, 1.5rem); color: var(--c-ink); }
.up-title p { margin: 0.15rem 0 0; font-size: var(--fs-sm); color: var(--c-text-muted); }
.up-nav { display: inline-flex; gap: 0.25rem; padding: 0.2rem; background: var(--c-surface-2); border: 1px solid var(--c-border); border-radius: var(--radius-pill, 999px); }
.up-nav-btn { padding: 0.35rem 0.85rem; font: inherit; font-size: var(--fs-sm); font-weight: 600; color: var(--c-text-muted); cursor: pointer; background: transparent; border: 0; border-radius: var(--radius-pill, 999px); }
.up-nav-btn:hover { color: var(--c-ink); background: var(--c-surface); }
.up-msg { margin: 0; padding: 0.7rem 1rem; color: #c9302c; background: #c9302c14; border-radius: 12px; }
.up-status { margin: 0; font-size: var(--fs-sm); color: var(--c-text-muted); }

.up-hero { --hc: #2e9e6b; display: flex; flex-wrap: wrap; align-items: stretch; gap: 1.5rem 2rem; padding: 1.5rem 1.8rem; color: #fff; background: linear-gradient(120deg, #1b1620 0%, color-mix(in srgb, var(--hc) 38%, #1b1620) 100%); border-radius: 22px; box-shadow: 0 18px 40px -22px color-mix(in srgb, var(--hc) 70%, #000); }
.up-clock { display: flex; flex: 0 0 13rem; flex-direction: column; justify-content: center; gap: 0.2rem; }
.up-clock strong { font-size: 4rem; font-weight: 800; line-height: 1; letter-spacing: -0.04em; font-variant-numeric: tabular-nums; color: color-mix(in srgb, var(--hc) 55%, #fff); }
.up-clock span { font-size: var(--fs-sm); font-weight: 700; }
.up-clock small { font-size: 0.7rem; color: #ffffffa6; }
.up-meter { display: block; height: 0.5rem; margin: 0.45rem 0 0.2rem; overflow: hidden; background: #ffffff26; border-radius: 99px; }
.up-meter b { display: block; height: 100%; background: var(--hc); border-radius: 99px; transition: width 0.4s ease; }
.up-last { display: flex; flex: 1 1 18rem; flex-direction: column; align-items: flex-start; gap: 0.3rem; min-width: 0; }
.up-last h2 { margin: 0.25rem 0 0; font-size: 0.72rem; font-weight: 700; letter-spacing: 0.08em; text-transform: uppercase; color: #ffffffa6; }
.up-last p { margin: 0; }
.up-when { font-size: 1.25rem; font-weight: 800; font-variant-numeric: tabular-nums; }
.up-when small { font-size: var(--fs-sm); font-weight: 600; color: #ffffffbf; }
.up-what { font-size: 1rem; font-weight: 500; color: #f7f2ea; }
.up-who { font-size: var(--fs-sm); color: #ffffffbf; }
.up-tag { --fc: #6f6962; display: inline-flex; align-items: center; padding: 0.2rem 0.65rem; font-size: 0.72rem; font-weight: 800; letter-spacing: 0.04em; text-transform: uppercase; color: #fff; background: var(--fc); border-radius: 99px; }
.up-tag--sm { padding: 0.12rem 0.5rem; font-size: 0.64rem; }
.up-tag--plain { color: var(--c-text-muted); background: var(--c-surface-2); border: 1px solid var(--c-border); }
.up-tag--plain.is-late { color: #c9302c; background: #c9302c14; border-color: #c9302c40; }
.up-stats { display: flex; flex: 0 1 12rem; flex-direction: column; gap: 0.7rem; margin: 0; padding: 0.9rem 1.1rem; background: #ffffff14; border: 1px solid #ffffff22; border-radius: 16px; }
.up-stats div { display: flex; align-items: baseline; justify-content: space-between; gap: 0.8rem; }
.up-stats dt { font-size: 0.7rem; font-weight: 700; letter-spacing: 0.06em; text-transform: uppercase; color: #ffffffa6; }
.up-stats dd { margin: 0; font-size: 1.4rem; font-weight: 800; font-variant-numeric: tabular-nums; }
.up-stats .is-alert dd { color: #ffb4ae; }

.up-grid { display: grid; grid-template-columns: minmax(0, 2fr) minmax(0, 1fr); gap: 1.25rem; align-items: start; }
@media (max-width: 62rem) { .up-grid { grid-template-columns: minmax(0, 1fr); } }
.up-card { display: flex; flex-direction: column; gap: 1rem; min-width: 0; padding: 1.25rem 1.4rem 1.35rem; background: var(--c-surface); border: 1px solid var(--c-border); border-radius: 20px; box-shadow: 0 1px 2px #1515150a, 0 12px 30px -22px #15151540; }
.up-card-head { display: flex; flex-wrap: wrap; align-items: flex-start; justify-content: space-between; gap: 0.75rem; }
.up-card-head h2 { margin: 0; font-size: 1.02rem; font-weight: 800; color: var(--c-ink); }
.up-card-head p { margin: 0.1rem 0 0; font-size: var(--fs-xs); color: var(--c-text-muted); }
.up-toggle { display: inline-flex; align-items: center; gap: 0.4rem; font-size: var(--fs-xs); font-weight: 600; color: var(--c-text-muted); cursor: pointer; }
.up-empty { margin: 0; padding: 1.2rem; font-size: var(--fs-sm); text-align: center; color: var(--c-text-muted); border: 1px dashed var(--c-border-strong); border-radius: 14px; }
.up-empty--ok { color: #2e7d5c; border-color: #2e9e6b66; background: #2e9e6b0f; }

.up-list { display: flex; flex-direction: column; gap: 0.5rem; margin: 0; padding: 0; list-style: none; }
.up-row { --fc: #6f6962; display: flex; align-items: center; gap: 0.9rem; padding: 0.7rem 0.9rem; background: color-mix(in srgb, var(--fc) 6%, var(--c-surface)); border: 1px solid color-mix(in srgb, var(--fc) 25%, var(--c-border)); border-left: 4px solid var(--fc); border-radius: 14px; }
.up-days { display: flex; flex: none; flex-direction: column; align-items: center; min-width: 3rem; line-height: 1.1; color: var(--fc); }
.up-days b { font-size: 1.5rem; font-weight: 800; font-variant-numeric: tabular-nums; }
.up-days small { font-size: 0.65rem; font-weight: 700; text-transform: uppercase; }
.up-info { display: flex; flex: 1; flex-direction: column; gap: 0.1rem; min-width: 0; }
.up-info b { overflow: hidden; font-size: var(--fs-sm); color: var(--c-ink); text-overflow: ellipsis; white-space: nowrap; }
.up-info small { font-size: var(--fs-xs); color: var(--c-text-muted); }
.up-info-last { color: var(--c-text-faint) !important; }
.up-state { display: flex; flex: none; flex-direction: column; align-items: flex-end; gap: 0.25rem; }

.up-feed { display: flex; flex-direction: column; gap: 0.7rem; margin: 0; padding: 0 0 0 0.9rem; list-style: none; border-left: 2px solid var(--c-border); }
.up-feed li { --ac: #6e3f75; position: relative; display: flex; flex-direction: column; gap: 0.05rem; }
.up-feed li::before { content: ''; position: absolute; top: 0.35rem; left: -1.2rem; width: 0.55rem; height: 0.55rem; background: var(--ac); border-radius: 50%; box-shadow: 0 0 0 3px var(--c-surface); }
.up-feed b { font-size: var(--fs-sm); color: var(--ac); }
.up-feed span { font-size: var(--fs-sm); color: var(--c-ink); }
.up-feed small { font-size: var(--fs-xs); color: var(--c-text-muted); }
</style>
