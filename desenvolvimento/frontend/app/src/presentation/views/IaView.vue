<script setup lang="ts">
import { computed, onMounted, ref, watch } from 'vue'
import { providerInfo } from '@/domain/ai/AiAccount'
import { ACTION_GROUPS, ASSISTANT_ACTIONS, MAX_ASSISTANT_INPUT } from '@/domain/ai/Assistant'
import { container } from '@/infrastructure/di/container'
import AssistantResultView from '../components/AssistantResultView.vue'
import SchedulePlanPreview from '../components/SchedulePlanPreview.vue'
import ScheduleReviewPanel from '../components/ScheduleReviewPanel.vue'
import { useAiAssistant } from '../composables/useAiAssistant'
import { useAssistantRun } from '../composables/useAssistantRun'
import AppShell from '../layouts/AppShell.vue'

const ai = useAiAssistant(container)
const run = useAssistantRun(container, () => ({ accountId: ai.accountId.value, model: ai.model.value }))
onMounted(async () => { void run.loadProjects(); await ai.load(); await ai.loadModels() })

const CUSTOM = '__custom__'
const picked = ref('')
const custom = ref('')
const useCustom = computed(() => picked.value === CUSTOM)
watch(ai.accountId, () => { picked.value = ''; custom.value = '' })

// Mantém o seletor sincronizado com o modelo escolhido (lista ou digitado).
const options = computed(() => ai.modelsInfo.value?.models ?? [])
const selectValue = computed({
  get: () => (useCustom.value ? CUSTOM : options.value.includes(ai.model.value) ? ai.model.value : ai.model.value ? CUSTOM : ''),
  set: (v: string) => {
    picked.value = v
    if (v === CUSTOM) { custom.value = options.value.includes(ai.model.value) ? '' : ai.model.value; ai.model.value = custom.value } else ai.model.value = v
  },
})
function onCustom(v: string) { custom.value = v; ai.model.value = v.trim() }

const info = computed(() => (ai.account.value ? providerInfo(ai.account.value.provider) : null))
const sourceLabel = computed(() => {
  const s = ai.modelsInfo.value?.source
  return s === 'provider' ? 'Lista consultada agora no provedor.' : s === 'cli' ? 'Sugestões para a sua assinatura — escolha “Outro modelo” para digitar um específico.' : s === 'fallback' ? 'Não foi possível consultar o provedor; use o modelo padrão da conta ou digite um.' : ''
})
const ready = computed(() => !!ai.account.value && !!ai.model.value)
const needsProject = computed(() => run.info.value.project !== 'none')
const needsRepos = computed(() => !!run.info.value.repositories)
const noRepos = computed(() => needsRepos.value && !!run.projectId.value && run.repositories.value.length === 0)
const projectRequired = computed(() => run.info.value.project === 'required')
const inputOk = computed(() => run.info.value.input === 'optional' || run.input.value.trim().length > 0)
const canRun = computed(() => ready.value && !run.running.value && inputOk.value && (!projectRequired.value || !!run.projectId.value) && !noRepos.value)
const missing = computed(() => !ready.value ? 'Escolha a conta e o modelo acima.' : projectRequired.value && !run.projectId.value ? 'Escolha o projeto.' : noRepos.value ? 'O projeto não tem repositórios cadastrados.' : !inputOk.value ? `Preencha: ${run.info.value.inputLabel.toLowerCase()}.` : '')
</script>

<template>
  <AppShell active-nav="ia">
    <div class="ia">
      <header class="ia-hero">
        <span class="ia-orb" aria-hidden="true">
          <svg width="30" height="30" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M12 3l1.9 5.1L19 10l-5.1 1.9L12 17l-1.9-5.1L5 10l5.1-1.9z" /><path d="M19 15l.8 2.2L22 18l-2.2.8L19 21l-.8-2.2L16 18l2.2-.8z" /></svg>
        </span>
        <h1>Assistente IA</h1>
        <p>Um copiloto para o seu projeto: resume, analisa e sugere a partir do cronograma, do diário, dos impactos e do código dos repositórios.</p>
      </header>

      <section class="ia-picker" aria-label="Conta e modelo" data-test="ia-picker">
        <p v-if="ai.error.value" class="ia-erro" role="alert" data-test="ia-error">{{ ai.error.value }}</p>

        <p v-if="ai.loading.value" class="ia-empty">Carregando contas de IA…</p>

        <div v-else-if="!ai.accounts.value.length" class="ia-empty ia-empty--cta" data-test="ia-no-accounts">
          <b>{{ ai.allCount.value ? 'Nenhuma conta de IA ativa.' : 'Nenhuma conta de IA cadastrada.' }}</b>
          <span>Cadastre ou conecte uma conta para escolher o modelo.</span>
          <RouterLink to="/configuracoes" class="ia-link">Ir para Configurações → IA</RouterLink>
        </div>

        <template v-else>
          <label class="ia-field">
            <span>Conta de IA</span>
            <select v-model="ai.accountId.value" class="app-field-select" data-test="ia-account" aria-label="Conta de IA">
              <option v-for="a in ai.accounts.value" :key="a.id" :value="a.id">
                {{ a.name }} — {{ providerInfo(a.provider).label }} · {{ a.authMode === 'Subscription' ? 'Assinatura' : a.isLocal ? 'Local' : 'API' }}{{ a.isDefault ? ' · padrão' : '' }}
              </option>
            </select>
          </label>

          <label class="ia-field">
            <span>Modelo</span>
            <select v-model="selectValue" class="app-field-select" data-test="ia-model" aria-label="Modelo" :disabled="ai.modelsLoading.value">
              <option v-if="ai.modelsLoading.value" value="">Carregando modelos…</option>
              <template v-else>
                <option v-for="m in options" :key="m" :value="m">{{ m }}{{ m === ai.modelsInfo.value?.defaultModel ? ' (padrão da conta)' : '' }}</option>
                <option :value="CUSTOM">Outro modelo…</option>
              </template>
            </select>
            <input v-if="useCustom || (!ai.modelsLoading.value && !options.length)" :value="custom || ai.model.value" class="app-field-input" type="text" data-test="ia-model-custom" placeholder="nome do modelo" aria-label="Nome do modelo" @input="onCustom(($event.target as HTMLInputElement).value)" />
          </label>

          <p class="ia-note" data-test="ia-source">{{ sourceLabel }} <span v-if="ai.modelsInfo.value?.message" class="ia-note--warn">({{ ai.modelsInfo.value.message }})</span></p>

          <div v-if="ai.account.value && info" class="ia-chosen" :style="{ '--pc': info.color }" data-test="ia-chosen">
            <span class="ia-logo" aria-hidden="true">{{ info.label[0] }}</span>
            <div>
              <b>{{ ai.account.value.name }}</b>
              <small>{{ info.label }} · {{ ai.account.value.authMode === 'Subscription' ? 'assinatura (CLI)' : ai.account.value.isLocal ? 'IA local' : 'chave de API' }}</small>
            </div>
            <span class="ia-model-pill" :class="{ off: !ai.model.value }">{{ ai.model.value || 'sem modelo' }}</span>
          </div>
        </template>
      </section>

      <section class="ia-actions" aria-label="Funções do assistente" data-test="ia-actions">
        <div v-for="g in ACTION_GROUPS" :key="g.id" class="ia-group" :data-test="`group-${g.id}`">
          <h2 class="ia-group-title">{{ g.title }}</h2>
          <div class="ia-group-grid">
            <button v-for="a in ASSISTANT_ACTIONS.filter((x) => x.group === g.id)" :key="a.id" type="button" class="ia-action" :class="{ on: run.action.value === a.id }" :style="{ '--ac': a.color }" :aria-pressed="run.action.value === a.id" :data-test="`action-${a.id}`" :disabled="run.running.value" @click="run.select(a.id)">
              <span class="ia-action-ico"><svg width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path v-for="d in a.icon" :key="d" :d="d" /></svg></span>
              <b>{{ a.title }}</b>
              <small>{{ a.description }}</small>
            </button>
          </div>
        </div>
      </section>

      <section class="ia-work" :style="{ '--ac': run.info.value.color }" data-test="ia-work">
        <header class="ia-work-head"><h2>{{ run.info.value.title }}</h2></header>
        <div class="ia-work-body">
          <label v-if="needsProject" class="ia-field">
            <span>Projeto <em v-if="!projectRequired">(opcional)</em></span>
            <select v-model="run.projectId.value" class="app-field-select" data-test="ia-project" aria-label="Projeto" :disabled="run.running.value">
              <option :value="null">{{ projectRequired ? 'Selecione o projeto…' : 'Nenhum (pergunta geral)' }}</option>
              <option v-for="p in run.projects.value" :key="p.id" :value="p.id">{{ p.name }}</option>
            </select>
          </label>
          <template v-if="needsRepos">
            <label v-if="run.repositories.value.length > 1" class="ia-field">
              <span>Repositório</span>
              <select v-model="run.repositoryUrl.value" class="app-field-select" data-test="ia-repository" aria-label="Repositório" :disabled="run.running.value">
                <option value="">Todos os repositórios do projeto ({{ run.repositories.value.length }})</option>
                <option v-for="r in run.repositories.value" :key="r.url" :value="r.url">{{ r.name }}</option>
              </select>
            </label>
            <p v-if="noRepos" class="ia-repo-warn" role="status" data-test="ia-no-repos">
              Este projeto não tem repositórios cadastrados. Adicione-os no cadastro do projeto e conecte o serviço em
              <RouterLink to="/configuracoes" class="ia-repo-link">Configurações → Repositórios de código</RouterLink>.
            </p>
            <p v-else class="ia-repo-note" data-test="ia-repo-note">
              <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M12 3l8 3v6c0 4.5-3.2 8.2-8 9-4.8-.8-8-4.5-8-9V6z" /><path d="M9 12l2 2 4-4" /></svg>
              <span>O Kronyx lê os repositórios pelas conexões cadastradas e envia a estrutura, o histórico e uma <b>amostra do código</b> ao modelo escolhido acima. Arquivos de credenciais (.env, chaves) não são lidos e segredos reconhecidos são ocultados — mas, com um provedor na nuvem, o código sai da sua infraestrutura. Use uma IA local se isso não for permitido.</span>
            </p>
          </template>
          <label class="ia-field">
            <span>{{ run.info.value.inputLabel }}</span>
            <textarea v-model="run.input.value" class="app-field-input ia-text" data-test="ia-input" rows="5" :maxlength="MAX_ASSISTANT_INPUT" :placeholder="run.info.value.inputPlaceholder" :disabled="run.running.value" @keydown.ctrl.enter.prevent="canRun && run.run()" @keydown.meta.enter.prevent="canRun && run.run()" />
          </label>
          <div class="ia-run">
            <button type="button" class="ia-go" data-test="ia-run" :disabled="!canRun" @click="run.run()">
              <span v-if="run.running.value" class="ia-spin" /> {{ run.running.value ? `Pensando… ${run.elapsed.value}s` : run.info.value.runLabel }}
            </button>
            <small v-if="missing && !run.running.value" class="ia-missing" data-test="ia-missing">{{ missing }}</small>
            <small v-else-if="!run.running.value" class="ia-hint">Ctrl/⌘ + Enter executa. As informações do projeto são enviadas ao modelo escolhido.</small>
          </div>
        </div>
      </section>

      <p v-if="run.error.value" class="ia-erro" role="alert" data-test="ia-run-error">{{ run.error.value }}</p>

      <div v-if="run.running.value" class="ia-skeleton" aria-busy="true" data-test="ia-running"><i /><i /><i /></div>

      <template v-if="run.result.value && !run.running.value">
        <ScheduleReviewPanel
          v-if="run.result.value.review" :review="run.result.value.review" :decisions="run.decisions.value" :project-id="run.reviewProject.value"
          :model="run.result.value.model" :duration-ms="run.result.value.durationMs"
          @approve="run.approve" @reject="run.reject" @undo="run.undoReject"
        />
        <AssistantResultView v-else :result="run.result.value" />
        <SchedulePlanPreview
          v-if="run.result.value.plan" :plan="run.result.value.plan" :projects="run.projects.value" :target-project-id="run.targetProjectId.value"
          :applying="run.applying.value" :applied="run.applied.value" :error="run.applyError.value"
          @update:target-project-id="run.targetProjectId.value = $event" @apply="run.apply()"
        />
      </template>
    </div>
  </AppShell>
</template>

<style scoped>
.ia { display: flex; flex-direction: column; gap: var(--space-5); width: 100%; min-height: var(--view-h, 30rem); }
.ia-hero { display: flex; flex-direction: column; align-items: center; gap: 0.5rem; padding: 2rem 1.5rem; text-align: center; color: #fff; background: radial-gradient(100% 140% at 20% 0%, #8a52a3 0%, transparent 60%), radial-gradient(80% 100% at 100% 100%, #d6b98c55 0%, transparent 60%), linear-gradient(135deg, #43234a, #151515); border-radius: var(--radius-lg); box-shadow: var(--shadow-md); }
.ia-orb { display: inline-flex; align-items: center; justify-content: center; width: 3.6rem; height: 3.6rem; color: #f3dfb8; background: #ffffff1f; border: 1px solid #ffffff40; border-radius: 50%; box-shadow: 0 0 40px #d6b98c80; }
.ia-hero h1 { margin: 0.3rem 0 0; font-size: 1.7rem; font-weight: 800; letter-spacing: -0.02em; }
.ia-hero p { max-width: 38rem; margin: 0; opacity: 0.85; }
.ia-picker { display: grid; grid-template-columns: repeat(auto-fit, minmax(16rem, 1fr)); gap: 1rem; padding: 1.25rem 1.5rem; background: var(--c-surface); border: 1px solid var(--c-border); border-radius: var(--radius-lg); box-shadow: var(--shadow-sm); }
.ia-picker > .ia-erro, .ia-picker > .ia-empty, .ia-picker > .ia-note, .ia-picker > .ia-chosen { grid-column: 1 / -1; }
.ia-field { display: flex; flex-direction: column; gap: 0.35rem; min-width: 0; font-size: var(--fs-xs); font-weight: 800; letter-spacing: 0.05em; text-transform: uppercase; color: var(--c-primary); }
.ia-field .app-field-select, .ia-field .app-field-input { font-weight: 500; letter-spacing: 0; text-transform: none; }
.ia-note { margin: -0.3rem 0 0; font-size: var(--fs-xs); color: var(--c-text-muted); }
.ia-note--warn { color: var(--c-danger); }
.ia-erro { margin: 0; padding: 0.6rem 0.9rem; font-size: var(--fs-sm); font-weight: 600; color: var(--c-danger); background: var(--c-danger-bg); border: 1px solid var(--c-danger-border); border-radius: var(--radius-md); }
.ia-empty { margin: 0; padding: 1rem; text-align: center; font-size: var(--fs-sm); color: var(--c-text-muted); }
.ia-empty--cta { display: flex; flex-direction: column; align-items: center; gap: 0.3rem; background: var(--c-surface-2); border: 1px dashed var(--c-border-strong); border-radius: var(--radius-md); }
.ia-empty--cta b { color: var(--c-ink); }
.ia-link { margin-top: 0.4rem; padding: 0.45rem 1.2rem; font-weight: 700; color: #fff; text-decoration: none; background: linear-gradient(135deg, #8a52a3, var(--c-primary)); border-radius: var(--radius-pill); }
.ia-chosen { --pc: #6e3f75; display: flex; align-items: center; gap: 0.8rem; padding: 0.7rem 0.9rem; background: color-mix(in srgb, var(--pc) 7%, var(--c-surface)); border: 1px solid color-mix(in srgb, var(--pc) 30%, var(--c-border)); border-left: 4px solid var(--pc); border-radius: var(--radius-md); }
.ia-chosen b { display: block; color: var(--c-ink); }
.ia-chosen small { color: var(--c-text-muted); }
.ia-logo { display: inline-flex; flex: none; align-items: center; justify-content: center; width: 2.2rem; height: 2.2rem; font-weight: 800; color: #fff; background: var(--pc); border-radius: 10px; }
.ia-model-pill { margin-left: auto; max-width: 50%; padding: 0.2rem 0.8rem; overflow: hidden; font-family: var(--font-mono); font-size: var(--fs-xs); font-weight: 700; text-overflow: ellipsis; white-space: nowrap; color: #f3dfb8; background: #151515; border-radius: var(--radius-pill); }
.ia-model-pill.off { color: var(--c-text-faint); background: var(--c-surface-3); }

.ia-actions { display: flex; flex-direction: column; gap: 1.25rem; }
.ia-group-title { margin: 0 0 0.6rem; font-size: 0.72rem; font-weight: 800; letter-spacing: 0.08em; text-transform: uppercase; color: var(--c-text-muted); }
.ia-group-grid { display: grid; grid-template-columns: repeat(auto-fill, minmax(14rem, 1fr)); gap: 0.75rem; }
.ia-action { --ac: #6e3f75; display: flex; flex-direction: column; align-items: flex-start; gap: 0.3rem; padding: 0.9rem 1rem; font: inherit; text-align: left; color: var(--c-text); cursor: pointer; background: var(--c-surface); border: 1px solid var(--c-border); border-top: 3px solid var(--ac); border-radius: var(--radius-lg); box-shadow: var(--shadow-xs); transition: transform var(--dur-2) var(--ease), box-shadow var(--dur-2) var(--ease), border-color var(--dur-2) var(--ease); }
.ia-action:hover:not(:disabled) { transform: translateY(-2px); box-shadow: var(--shadow-md); }
.ia-action:disabled { cursor: wait; opacity: 0.7; }
.ia-action.on { background: color-mix(in srgb, var(--ac) 7%, var(--c-surface)); border-color: var(--ac); box-shadow: 0 0 0 2px color-mix(in srgb, var(--ac) 30%, transparent), var(--shadow-sm); }
.ia-action-ico { display: inline-flex; align-items: center; justify-content: center; width: 2.2rem; height: 2.2rem; color: #fff; background: var(--ac); border-radius: 10px; box-shadow: 0 6px 12px -6px var(--ac); }
.ia-action b { color: var(--c-ink); }
.ia-action small { font-size: var(--fs-xs); line-height: 1.4; color: var(--c-text-muted); }
.ia-work { --ac: #6e3f75; overflow: hidden; background: var(--c-surface); border: 1px solid var(--c-border); border-left: 4px solid var(--ac); border-radius: var(--radius-lg); box-shadow: var(--shadow-sm); }
.ia-work-head { padding: 0.75rem 1.25rem; border-bottom: 1px solid var(--c-border); }
.ia-work-head h2 { margin: 0; font-size: var(--fs-h2); color: var(--ac); }
.ia-work-body { display: flex; flex-direction: column; gap: 0.9rem; padding: 1.1rem 1.25rem; }
.ia-field em { font-style: normal; font-weight: 500; letter-spacing: 0; text-transform: none; color: var(--c-text-faint); }
.ia-text { resize: vertical; min-height: 7rem; font-weight: 400; letter-spacing: 0; text-transform: none; }
.ia-run { display: flex; flex-wrap: wrap; align-items: center; gap: 0.6rem 1rem; }
.ia-go { display: inline-flex; align-items: center; gap: 0.6rem; padding: 0.65rem 1.6rem; font: inherit; font-weight: 700; color: #fff; cursor: pointer; background: linear-gradient(135deg, color-mix(in srgb, var(--ac) 70%, #fff), var(--ac)); border: 0; border-radius: var(--radius-pill); box-shadow: 0 10px 20px -10px var(--ac); transition: all var(--dur-1) var(--ease); }
.ia-go:hover:not(:disabled) { filter: brightness(1.07); transform: translateY(-1px); }
.ia-go:disabled { opacity: 0.5; cursor: not-allowed; box-shadow: none; }
.ia-spin { width: 0.9rem; height: 0.9rem; border: 2px solid #ffffff66; border-top-color: #fff; border-radius: 50%; animation: ia-spin 0.8s linear infinite; }
@keyframes ia-spin { to { transform: rotate(360deg); } }
.ia-missing { font-weight: 600; color: var(--c-danger); }
.ia-hint { color: var(--c-text-faint); }
.ia-repo-note { display: flex; gap: 0.6rem; margin: 0; padding: 0.65rem 0.9rem; font-size: var(--fs-xs); line-height: 1.5; color: var(--c-text-muted); background: var(--c-primary-50); border: 1px dashed var(--c-primary-200); border-radius: var(--radius-md); }
.ia-repo-note svg { flex: none; margin-top: 0.1rem; color: var(--c-primary); }
.ia-repo-warn { margin: 0; padding: 0.65rem 0.9rem; font-size: var(--fs-sm); font-weight: 600; color: #8a5a00; background: #fdf3d6; border-radius: var(--radius-md); }
.ia-repo-link { color: var(--c-primary); font-weight: 700; }
.ia-skeleton { display: grid; gap: 0.6rem; }
.ia-skeleton i { height: 4.2rem; border-radius: var(--radius-lg); background: linear-gradient(90deg, var(--c-surface-3) 25%, var(--c-surface-2) 37%, var(--c-surface-3) 63%); background-size: 400% 100%; animation: ia-shimmer 1.3s ease-in-out infinite; }
@keyframes ia-shimmer { 0% { background-position: 100% 50%; } 100% { background-position: 0 50%; } }
@media (prefers-reduced-motion: reduce) { .ia-spin, .ia-skeleton i { animation-duration: 3s; } }
@media (max-width: 560px) { .ia-chosen { flex-wrap: wrap; } .ia-model-pill { margin-left: 0; max-width: 100%; } }
</style>
