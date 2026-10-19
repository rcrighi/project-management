<script setup lang="ts">
import { useI18n } from '../i18n'
import { computed, onMounted } from 'vue'
import { useRouter } from 'vue-router'
import {
  ACTIVITY_LEVEL_COLORS, ACTIVITY_LEVEL_LABELS, ACTIVITY_LIMITS, activityLevel, formatPushDate, mostRecentPush, relativeTime,
  type ActivityLevel, type RepositoryActivity,
} from '@/domain/sourceControl/RepositoryActivity'
import { scmProviderInfo } from '@/domain/sourceControl/ScmConnection'
import { initials } from '@/domain/boards/Board'
import { container } from '@/infrastructure/di/container'
import { useRepositoryActivity } from '../composables/useRepositoryActivity'
const { tr, tl } = useI18n()

const props = defineProps<{ projectId: string; alwaysShow?: boolean }>()
const router = useRouter()
const activity = useRepositoryActivity(container, props.projectId)

const items = computed(() => activity.items.value)
const newest = computed(() => mostRecentPush(items.value))
const hasConnectionIssue = computed(() => items.value.some((r) => r.status === 'NoConnection'))
const levelOf = (r: RepositoryActivity): ActivityLevel | null => (r.lastPush ? activityLevel(r.lastPush.at) : null)
const accent = (r: RepositoryActivity) => (levelOf(r) ? ACTIVITY_LEVEL_COLORS[levelOf(r)!] : '#8d8782')

const summary = computed(() => {
  const levels = items.value.map(levelOf)
  return {
    active: levels.filter((l) => l === 'active').length,
    attention: levels.filter((l) => l === 'attention').length,
    stale: levels.filter((l) => l === 'stale').length,
    unknown: levels.filter((l) => l === null).length,
  }
})

const visible = computed(() => props.alwaysShow || items.value.length > 0 || activity.loading.value || !!activity.error.value)

onMounted(() => { void activity.load() })
defineExpose({ reload: activity.load })
</script>

<template>
  <section v-if="visible" class="rap" data-test="repo-activity">
    <header class="rap-head">
      <div class="rap-title">
        <span class="rap-icon" aria-hidden="true">
          <svg width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><circle cx="6" cy="6" r="2.5" /><circle cx="6" cy="18" r="2.5" /><circle cx="18" cy="8" r="2.5" /><path d="M6 8.5v7" /><path d="M18 10.5c0 4-6 3-11 6" /></svg>
        </span>
        <div>
          <h2>{{ tr('repositoryActivityPanel.repositoriosDeCodigo') }}</h2>
          <p>{{ tr('repositoryActivityPanel.ultimaAtualizacaoQuemPublicouE') }}</p>
        </div>
      </div>
      <ul v-if="items.length" class="rap-chips" data-test="repo-summary" :aria-label="tr('repositoryActivityPanel.resumoDosRepositorios')">
        <li v-if="summary.active" style="--cc: #2e9e6b"><b>{{ summary.active }}</b> {{ summary.active === 1 ? 'ativo' : 'ativos' }}</li>
        <li v-if="summary.attention" style="--cc: #e8a013"><b>{{ summary.attention }}</b> {{ tr('repositoryActivityPanel.emAtencao') }}</li>
        <li v-if="summary.stale" style="--cc: #c9302c"><b>{{ summary.stale }}</b> {{ summary.stale === 1 ? 'parado' : 'parados' }}</li>
        <li v-if="summary.unknown" style="--cc: #8d8782"><b>{{ summary.unknown }}</b> {{ tr('repositoryActivityPanel.semDados') }}</li>
      </ul>
      <button type="button" class="rap-refresh" data-test="repo-refresh" :disabled="activity.loading.value" :title="tr('repositoryActivityPanel.consultarNovamente')" :aria-label="tr('repositoryActivityPanel.consultarRepositoriosNovamente')" @click="activity.load">
        <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" :class="{ spin: activity.loading.value }"><path d="M3 12a9 9 0 0 1 15-6.7L21 8" /><path d="M21 3v5h-5" /><path d="M21 12a9 9 0 0 1-15 6.7L3 16" /><path d="M3 21v-5h5" /></svg>
      </button>
    </header>

    <p v-if="activity.error.value" class="rap-msg rap-msg--bad" role="alert" data-test="repo-error">{{ activity.error.value }}</p>

    <ul v-else-if="activity.loading.value && !items.length" class="rap-grid" data-test="repo-loading" :aria-label="tr('repositoryActivityPanel.consultandoOsRepositorios')">
      <li v-for="n in 2" :key="n" class="rap-card rap-card--skeleton"><i /><i /><i /></li>
    </ul>

    <div v-else-if="!items.length" class="rap-empty" data-test="repo-empty">
      <svg width="34" height="34" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.6" stroke-linecap="round" stroke-linejoin="round"><circle cx="6" cy="6" r="2.5" /><circle cx="6" cy="18" r="2.5" /><circle cx="18" cy="8" r="2.5" /><path d="M6 8.5v7" /><path d="M18 10.5c0 4-6 3-11 6" /></svg>
      <h3>{{ tr('repositoryActivityPanel.nenhumRepositorioCadastradoNesteProj') }}</h3>
      <p>{{ tr('repositoryActivityPanel.informeOsRepositoriosDeCodigo') }}</p>
    </div>

    <ul v-else class="rap-grid" data-test="repo-list">
      <li v-for="r in items" :key="r.url" class="rap-card" :class="{ 'is-off': !r.lastPush }" :style="{ '--ac': accent(r), '--pc': scmProviderInfo(r.provider ?? 'Other').color }" data-test="repo-row">
        <header class="rap-card-head">
          <span class="rap-logo" aria-hidden="true">{{ r.provider ? scmProviderInfo(r.provider).label[0] : '?' }}</span>
          <div class="rap-name">
            <b :title="r.url">{{ r.name }}</b>
            <small>{{ r.provider ? scmProviderInfo(r.provider).label : tl('Sem conexão') }}<template v-if="r.connectionName"> · {{ r.connectionName }}</template></small>
          </div>
          <span v-if="levelOf(r)" class="rap-status" :class="`is-${levelOf(r)}`" data-test="repo-level"><i />{{ ACTIVITY_LEVEL_LABELS[levelOf(r)!] }}</span>
        </header>

        <template v-if="r.status === 'Ok' && r.lastPush">
          <div class="rap-when" data-test="repo-date">
            <span class="rap-ago" :class="`is-${levelOf(r)}`">{{ relativeTime(r.lastPush.at) }}</span>
            <small>{{ formatPushDate(r.lastPush.at) }}</small>
          </div>

          <dl class="rap-meta">
            <div data-test="repo-author">
              <dt>{{ tr('repositoryActivityPanel.publicadoPor') }}</dt>
              <dd class="rap-who"><span class="rap-avatar" aria-hidden="true">{{ initials(r.lastPush.author) }}</span><span>{{ r.lastPush.author }}</span></dd>
            </div>
            <div data-test="repo-branch">
              <dt>{{ tr('repositoryActivityPanel.branch') }}</dt>
              <dd>
                <span class="rap-branch">
                  <svg width="12" height="12" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.4" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><circle cx="6" cy="5" r="2" /><circle cx="6" cy="19" r="2" /><circle cx="18" cy="9" r="2" /><path d="M6 7v10" /><path d="M18 11c0 4-12 2-12 6" /></svg>
                  {{ r.lastPush.branch }}
                </span>
                <code v-if="r.lastPush.sha" class="rap-sha">{{ r.lastPush.sha }}</code>
              </dd>
            </div>
          </dl>

          <p v-if="r.lastPush.message" class="rap-commit" data-test="repo-message" :title="r.lastPush.message">{{ r.lastPush.message }}</p>
          <small v-if="r.branch" class="rap-follow">{{ tr('repositoryActivityPanel.acompanhandoSomenteABranch') }} <b>{{ r.branch }}</b></small>
        </template>

        <p v-else class="rap-note" :class="{ 'rap-note--bad': r.status === 'Error' }" data-test="repo-note">
          <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><circle cx="12" cy="12" r="9" /><path d="M12 8v5" /><path d="M12 16.5v.01" /></svg>
          <span>{{ r.message }}</span>
        </p>
      </li>
    </ul>

    <footer v-if="items.length" class="rap-foot">
      <p v-if="newest?.lastPush" data-test="repo-newest">
        {{ tr('repositoryActivityPanel.envioMaisRecenteDoProjeto') }} <b>{{ newest.name }}</b> · {{ newest.lastPush.branch }} · {{ relativeTime(newest.lastPush.at) }}
      </p>
      <p class="rap-legend">{{ tr('repositoryActivityPanel.ativoMenosDeAttentionDias', { attention: ACTIVITY_LIMITS.attention, attention2: ACTIVITY_LIMITS.attention, n: ACTIVITY_LIMITS.stale - 1, stale: ACTIVITY_LIMITS.stale }) }}</p>
      <p v-if="hasConnectionIssue" class="rap-help" data-test="repo-help">
        {{ tr('repositoryActivityPanel.paraAcompanharUmRepositorioSem') }}
        <button type="button" class="rap-link" @click="router.push('/configuracoes')">{{ tr('common.configuracoesRepositoriosDeCodigo') }}</button>.
      </p>
    </footer>
  </section>
</template>

<style scoped>
.rap { position: relative; display: flex; flex-direction: column; gap: 1.1rem; min-width: 0; padding: 1.3rem 1.5rem 1.2rem; overflow: hidden; background: var(--c-surface); border: 1px solid var(--c-border); border-radius: 22px; box-shadow: 0 1px 2px #1515150a, 0 18px 40px -26px #15151555; }
.rap::before { content: ''; position: absolute; inset: 0 0 auto 0; height: 4px; background: linear-gradient(90deg, #8a52a3, #6e3f75 45%, #d6b98c); }
.rap-head { display: flex; flex-wrap: wrap; align-items: center; gap: 0.8rem 1rem; }
.rap-title { display: flex; flex: 1 1 16rem; align-items: center; gap: 0.8rem; min-width: 0; }
.rap-icon { display: inline-flex; flex: none; align-items: center; justify-content: center; width: 2.6rem; height: 2.6rem; color: #fff; background: linear-gradient(135deg, #8a52a3, #5a2f66); border-radius: 14px; box-shadow: 0 10px 20px -10px #6e3f75; }
.rap-title h2 { margin: 0; font-size: 1.08rem; font-weight: 800; letter-spacing: -0.01em; color: var(--c-ink); }
.rap-title p { margin: 0.1rem 0 0; font-size: var(--fs-xs); color: var(--c-text-muted); }
.rap-chips { display: flex; flex-wrap: wrap; gap: 0.4rem; margin: 0; padding: 0; list-style: none; }
.rap-chips li { --cc: #8d8782; display: inline-flex; align-items: center; gap: 0.35rem; padding: 0.25rem 0.75rem; font-size: var(--fs-xs); font-weight: 600; color: color-mix(in srgb, var(--cc) 70%, var(--c-ink)); background: color-mix(in srgb, var(--cc) 12%, var(--c-surface)); border: 1px solid color-mix(in srgb, var(--cc) 30%, transparent); border-radius: var(--radius-pill); }
.rap-chips b { font-size: 0.9rem; }
.rap-refresh { display: inline-flex; flex: none; align-items: center; justify-content: center; width: 2.2rem; height: 2.2rem; color: var(--c-primary); cursor: pointer; background: var(--c-primary-50); border: 1px solid var(--c-primary-200); border-radius: 50%; transition: all var(--dur-1) var(--ease); }
.rap-refresh:hover:not(:disabled) { color: #fff; background: var(--c-primary); transform: rotate(40deg); }
.rap-refresh:disabled { cursor: wait; opacity: 0.7; }
.spin { animation: rap-spin 0.9s linear infinite; }
@keyframes rap-spin { to { transform: rotate(360deg); } }
.rap-msg { margin: 0; padding: 0.8rem 1rem; font-size: var(--fs-sm); color: var(--c-text-muted); background: var(--c-surface-2); border-radius: var(--radius-md); }
.rap-msg--bad { font-weight: 600; color: var(--c-danger); background: var(--c-danger-bg); }
.rap-grid { display: grid; grid-template-columns: repeat(auto-fill, minmax(min(100%, 21rem), 1fr)); gap: 0.9rem; margin: 0; padding: 0; list-style: none; }
.rap-card { --ac: #8d8782; --pc: #6e3f75; position: relative; display: flex; flex-direction: column; gap: 0.85rem; min-width: 0; padding: 1rem 1.1rem 1.05rem; overflow: hidden; background: linear-gradient(165deg, color-mix(in srgb, var(--ac) 9%, var(--c-surface)) 0%, var(--c-surface) 55%); border: 1px solid color-mix(in srgb, var(--ac) 28%, var(--c-border)); border-radius: 18px; transition: transform var(--dur-2) var(--ease), box-shadow var(--dur-2) var(--ease); }
.rap-card::after { content: ''; position: absolute; top: -2.5rem; right: -2.5rem; width: 7rem; height: 7rem; background: radial-gradient(circle, color-mix(in srgb, var(--ac) 22%, transparent), transparent 70%); pointer-events: none; }
.rap-card:hover { transform: translateY(-2px); box-shadow: 0 16px 30px -18px color-mix(in srgb, var(--ac) 70%, #000); }
.rap-card.is-off { background: var(--c-surface-2); border-style: dashed; }
.rap-card-head { display: flex; align-items: center; gap: 0.7rem; min-width: 0; }
.rap-logo { display: inline-flex; flex: none; align-items: center; justify-content: center; width: 2.3rem; height: 2.3rem; font-weight: 800; color: #fff; background: linear-gradient(135deg, color-mix(in srgb, var(--pc) 80%, #fff), var(--pc)); border-radius: 11px; box-shadow: 0 8px 14px -8px var(--pc); }
.rap-name { display: flex; flex: 1; flex-direction: column; min-width: 0; }
.rap-name b { overflow: hidden; text-overflow: ellipsis; white-space: nowrap; color: var(--c-ink); }
.rap-name small { overflow: hidden; text-overflow: ellipsis; white-space: nowrap; font-size: var(--fs-xs); color: var(--c-text-muted); }
.rap-status { --sc: #2e9e6b; display: inline-flex; flex: none; align-items: center; gap: 0.35rem; padding: 0.18rem 0.6rem; font-size: 0.66rem; font-weight: 800; letter-spacing: 0.04em; text-transform: uppercase; color: color-mix(in srgb, var(--sc) 75%, var(--c-ink)); background: color-mix(in srgb, var(--sc) 14%, var(--c-surface)); border-radius: var(--radius-pill); }
.rap-status i { width: 0.45rem; height: 0.45rem; background: var(--sc); border-radius: 50%; }
.rap-status.is-active { --sc: #2e9e6b; }
.rap-status.is-active i { animation: rap-pulse 1.8s ease-out infinite; }
.rap-status.is-attention { --sc: #e8a013; }
.rap-status.is-stale { --sc: #c9302c; }
@keyframes rap-pulse { 0% { box-shadow: 0 0 0 0 #2e9e6b88; } 100% { box-shadow: 0 0 0 0.45rem #2e9e6b00; } }
.rap-when { display: flex; flex-direction: column; gap: 0.05rem; }
.rap-ago { font-size: 1.55rem; font-weight: 800; letter-spacing: -0.02em; line-height: 1.1; color: var(--ac); }
.rap-when small { font-size: var(--fs-xs); font-variant-numeric: tabular-nums; color: var(--c-text-muted); }
.rap-meta { display: grid; grid-template-columns: repeat(auto-fit, minmax(8rem, 1fr)); gap: 0.6rem 1rem; margin: 0; }
.rap-meta > div { display: flex; flex-direction: column; gap: 0.25rem; min-width: 0; }
.rap-meta dt { font-size: 0.64rem; font-weight: 800; letter-spacing: 0.07em; text-transform: uppercase; color: var(--c-text-faint); }
.rap-meta dd { display: flex; flex-wrap: wrap; align-items: center; gap: 0.4rem; min-width: 0; margin: 0; font-size: var(--fs-sm); font-weight: 600; color: var(--c-ink); }
.rap-who span:last-child { overflow: hidden; text-overflow: ellipsis; white-space: nowrap; }
.rap-avatar { display: inline-flex; flex: none; align-items: center; justify-content: center; width: 1.7rem; height: 1.7rem; font-size: 0.66rem; font-weight: 800; color: #fff; background: linear-gradient(135deg, #8a52a3, #5a2f66); border-radius: 50%; box-shadow: 0 0 0 2px var(--c-surface); }
.rap-branch { display: inline-flex; align-items: center; gap: 0.3rem; max-width: 100%; padding: 0.1rem 0.6rem; overflow: hidden; text-overflow: ellipsis; white-space: nowrap; font-family: var(--font-mono); font-size: var(--fs-xs); color: var(--c-primary); background: var(--c-primary-50); border: 1px solid var(--c-primary-200); border-radius: var(--radius-pill); }
.rap-sha { padding: 0.05rem 0.4rem; font-family: var(--font-mono); font-size: 0.68rem; color: var(--c-text-muted); background: var(--c-surface-3); border-radius: 6px; }
.rap-commit { margin: 0; padding: 0.5rem 0.75rem; overflow: hidden; text-overflow: ellipsis; white-space: nowrap; font-size: var(--fs-xs); color: var(--c-text-muted); background: color-mix(in srgb, var(--c-ink) 4%, transparent); border-left: 3px solid color-mix(in srgb, var(--ac) 60%, transparent); border-radius: 0 10px 10px 0; }
.rap-follow { font-size: var(--fs-xs); color: var(--c-text-faint); }
.rap-note { display: flex; align-items: flex-start; gap: 0.5rem; margin: 0; font-size: var(--fs-sm); color: var(--c-text-muted); }
.rap-note svg { flex: none; margin-top: 0.1rem; }
.rap-note--bad { font-weight: 600; color: var(--c-danger); }
.rap-empty { display: flex; flex-direction: column; align-items: center; gap: 0.35rem; padding: 2rem 1rem; text-align: center; color: var(--c-text-muted); background: var(--c-surface-2); border: 1px dashed var(--c-border-strong); border-radius: 18px; }
.rap-empty h3 { margin: 0.2rem 0 0; font-size: 1rem; color: var(--c-ink); }
.rap-empty p { max-width: 34rem; margin: 0; font-size: var(--fs-sm); }
.rap-card--skeleton { gap: 0.7rem; }
.rap-card--skeleton i { display: block; height: 1rem; background: linear-gradient(90deg, var(--c-surface-3), var(--c-surface-2), var(--c-surface-3)); background-size: 200% 100%; border-radius: 8px; animation: rap-shimmer 1.2s linear infinite; }
.rap-card--skeleton i:nth-child(1) { width: 55%; } .rap-card--skeleton i:nth-child(2) { height: 1.8rem; width: 40%; } .rap-card--skeleton i:nth-child(3) { width: 80%; }
@keyframes rap-shimmer { to { background-position: -200% 0; } }
.rap-foot { display: flex; flex-direction: column; gap: 0.25rem; }
.rap-foot p { margin: 0; font-size: var(--fs-xs); color: var(--c-text-muted); }
.rap-legend { color: var(--c-text-faint) !important; }
.rap-link { padding: 0; font: inherit; font-weight: 700; color: var(--c-primary); text-decoration: underline; cursor: pointer; background: none; border: 0; }
@media (prefers-reduced-motion: reduce) { .rap-status.is-active i, .spin, .rap-card--skeleton i { animation: none; } .rap-card, .rap-refresh { transition: none; } }
</style>
