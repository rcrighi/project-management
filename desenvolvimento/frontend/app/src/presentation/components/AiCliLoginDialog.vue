<script setup lang="ts">
import { useI18n } from '../i18n'
import { computed, ref, watch } from 'vue'
import { providerInfo, type AiLoginStatus, type AiProvider } from '@/domain/ai/AiAccount'
const { tr, tl } = useI18n()

const props = defineProps<{ provider: AiProvider | null; status: AiLoginStatus | null; busy?: boolean; error?: string }>()
const emit = defineEmits<{ close: []; submit: [code: string]; retry: [] }>()

const code = ref('')
const copied = ref(false)
const info = computed(() => (props.provider ? providerInfo(props.provider) : null))
const state = computed(() => props.status?.state ?? 'Starting')
const finished = computed(() => ['Completed', 'Failed', 'Cancelled'].includes(state.value))
const step = computed(() => (state.value === 'Completed' ? 3 : state.value === 'Verifying' ? 3 : props.status?.url ? 2 : 1))

watch(() => props.provider, () => { code.value = ''; copied.value = false })

const openLink = () => { if (props.status?.url) window.open(props.status.url, '_blank', 'noopener') }
async function copyCode() {
  if (!props.status?.deviceCode) return
  try { await navigator.clipboard.writeText(props.status.deviceCode); copied.value = true; setTimeout(() => (copied.value = false), 1800) } catch { /* sem permissão */ }
}
function submit() { if (code.value.trim()) { emit('submit', code.value); code.value = '' } }
</script>

<template>
  <Teleport to="body">
    <div v-if="provider && info" class="lg-backdrop" data-test="login-dialog" @click.self="emit('close')">
      <section class="lg" role="dialog" aria-modal="true" :aria-label="`Conectar ${info.cli?.product}`" :style="{ '--pc': info.color }">
        <header class="lg-head">
          <span class="lg-logo" aria-hidden="true">{{ info.label[0] }}</span>
          <div>
            <h2>{{ tr('aiCliLoginDialog.conectarProduct', { product: info.cli?.product }) }}</h2>
            <p>{{ tr('aiCliLoginDialog.entrePeloNavegadorComA') }}</p>
          </div>
          <button type="button" class="lg-x" :aria-label="tr('common.fechar')" data-test="login-close" @click="emit('close')"><svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M18 6 6 18" /><path d="M6 6l12 12" /></svg></button>
        </header>

        <ol class="lg-steps" aria-hidden="true">
          <li :class="{ on: step >= 1 }">{{ tr('aiCliLoginDialog.preparar') }}</li><li :class="{ on: step >= 2 }">{{ tr('aiCliLoginDialog.autorizar') }}</li><li :class="{ on: step >= 3 }">{{ tr('aiCliLoginDialog.conectar') }}</li>
        </ol>

        <div class="lg-body">
          <!-- concluído -->
          <div v-if="state === 'Completed'" class="lg-result ok" data-test="login-done">
            <span class="lg-check">✓</span>
            <h3>{{ tr('aiCliLoginDialog.contaConectada') }}</h3>
            <p>{{ tr('aiCliLoginDialog.aAssinaturaJaPodeSer') }}</p>
          </div>

          <!-- falhou / cancelado -->
          <div v-else-if="finished" class="lg-result bad" role="alert" data-test="login-failed">
            <span class="lg-check">!</span>
            <h3>{{ tr('aiCliLoginDialog.naoFoiPossivelConectar') }}</h3>
            <p>{{ status?.message ?? tl('O login foi interrompido.') }}</p>
            <button type="button" class="lg-primary" @click="emit('retry')">{{ tr('aiCliLoginDialog.tentarNovamente') }}</button>
          </div>

          <!-- aguardando o link -->
          <div v-else-if="!status?.url || (provider === 'OpenAI' && !status?.deviceCode)" class="lg-wait" data-test="login-starting">
            <span class="lg-spin" /> {{ tr('aiCliLoginDialog.preparandoOLoginNoServidor') }}
          </div>

          <!-- autorizar no navegador -->
          <template v-else>
            <div class="lg-step">
              <b>{{ tr('aiCliLoginDialog.1AbraAPaginaDe') }}</b>
              <button type="button" class="lg-primary" data-test="login-open" @click="openLink">{{ tr('aiCliLoginDialog.abrirPaginaDeLogin') }}</button>
              <small>{{ tr('aiCliLoginDialog.seAPaginaNaoAbrir') }} <a :href="status.url" target="_blank" rel="noopener noreferrer">{{ tr('aiCliLoginDialog.useEsteLink') }}</a>.</small>
            </div>

            <div v-if="status.deviceCode" class="lg-step" data-test="login-device">
              <b>{{ tr('aiCliLoginDialog.2DigiteEsteCodigoQuando') }}</b>
              <button type="button" class="lg-code" :title="tl('Copiar código')" @click="copyCode"><code>{{ status.deviceCode }}</code><span>{{ copied ? 'copiado' : 'copiar' }}</span></button>
              <small class="lg-wait-line"><span class="lg-spin" /> {{ tr('aiCliLoginDialog.aguardandoAAutorizacaoEstaJanela') }}</small>
            </div>

            <form v-else class="lg-step" @submit.prevent="submit">
              <b>{{ tr('aiCliLoginDialog.2ColeAquiOCodigo') }}</b>
              <div class="lg-paste">
                <input v-model="code" data-test="login-code" class="lg-input" type="text" autocomplete="off" spellcheck="false" :placeholder="tr('aiCliLoginDialog.codigoDeAutorizacao')" :disabled="state === 'Verifying' || busy" />
                <button type="submit" class="lg-primary" data-test="login-send" :disabled="!code.trim() || state === 'Verifying' || busy">{{ state === 'Verifying' ? 'Verificando…' : tl('Conectar') }}</button>
              </div>
              <small v-if="provider === 'Anthropic'" class="lg-hint" data-test="login-hint">{{ tr('aiCliLoginDialog.useOBotao') }} <b>{{ tr('aiCliLoginDialog.copiar') }}</b> {{ tr('aiCliLoginDialog.daPaginaDaAnthropicO') }}</small>
              <small v-if="state === 'Verifying'" class="lg-wait-line"><span class="lg-spin" /> {{ tr('aiCliLoginDialog.confirmandoComOProvedor') }}</small>
            </form>
          </template>

          <p v-if="error" class="lg-erro" role="alert" data-test="login-error">{{ error }}</p>
        </div>

        <footer class="lg-foot">
          <small>{{ tr('aiCliLogin.linkValid') }} {{ provider === 'OpenAI' ? tr('aiCliLogin.authorizeInWindow') : tr('aiCliLogin.codeOnce') }}</small>
          <button type="button" class="app-btn app-btn--outline" @click="emit('close')">{{ finished ? tl('Fechar') : tl('Cancelar') }}</button>
        </footer>
      </section>
    </div>
  </Teleport>
</template>

<style scoped>
.lg-backdrop { position: fixed; inset: 0; z-index: 88; display: flex; align-items: center; justify-content: center; padding: 1rem; background: radial-gradient(80% 80% at 50% 0%, #43234a99, #151515cc); backdrop-filter: blur(5px); }
.lg { --pc: #6e3f75; display: flex; flex-direction: column; width: min(32rem, 100%); max-height: calc(100vh - 2rem); overflow: hidden; background: var(--c-surface); border: 1px solid #ffffff2e; border-radius: var(--radius-lg); box-shadow: 0 30px 80px -20px #000000a0; }
.lg-head { position: relative; display: flex; align-items: center; gap: 0.85rem; padding: 1.1rem 1.3rem; color: #fff; background: radial-gradient(120% 160% at 0% 0%, color-mix(in srgb, var(--pc) 70%, #fff) 0%, transparent 60%), linear-gradient(135deg, #43234a, #1d0f22); }
.lg-logo { display: inline-flex; flex: none; align-items: center; justify-content: center; width: 2.6rem; height: 2.6rem; font-weight: 800; background: var(--pc); border: 1px solid #ffffff55; border-radius: 12px; box-shadow: 0 8px 18px -8px var(--pc); }
.lg-head h2 { margin: 0; font-size: 1.05rem; font-weight: 800; }
.lg-head p { margin: 0; font-size: var(--fs-xs); opacity: 0.8; }
.lg-x { position: absolute; top: 0.7rem; right: 0.7rem; display: inline-flex; align-items: center; justify-content: center; width: 1.9rem; height: 1.9rem; color: #fff; cursor: pointer; background: #ffffff26; border: 0; border-radius: 50%; }
.lg-x:hover { background: #ffffff4d; }
.lg-steps { display: flex; margin: 0; padding: 0; list-style: none; background: var(--c-surface-2); border-bottom: 1px solid var(--c-border); }
.lg-steps li { flex: 1; padding: 0.55rem 0; font-size: var(--fs-xs); font-weight: 700; text-align: center; color: var(--c-text-faint); border-bottom: 3px solid transparent; transition: all var(--dur-2) var(--ease); }
.lg-steps li.on { color: var(--c-primary); border-bottom-color: var(--c-primary); }
.lg-body { display: flex; flex-direction: column; gap: 1rem; padding: 1.3rem; overflow-y: auto; }
.lg-step { display: flex; flex-direction: column; align-items: flex-start; gap: 0.55rem; margin: 0; }
.lg-step > b { font-size: var(--fs-sm); color: var(--c-ink); }
.lg-step small { color: var(--c-text-muted); }
.lg-primary { padding: 0.55rem 1.3rem; font: inherit; font-size: var(--fs-sm); font-weight: 700; color: #fff; cursor: pointer; background: linear-gradient(135deg, #8a52a3, var(--c-primary)); border: 0; border-radius: var(--radius-pill); box-shadow: 0 8px 16px -8px #6e3f75b0; transition: all var(--dur-1) var(--ease); }
.lg-primary:hover:not(:disabled) { filter: brightness(1.08); transform: translateY(-1px); }
.lg-primary:disabled { opacity: 0.5; cursor: not-allowed; box-shadow: none; }
.lg-code { display: inline-flex; align-items: center; gap: 0.8rem; padding: 0.6rem 0.7rem 0.6rem 1.1rem; font: inherit; cursor: pointer; background: #151515; border: 0; border-radius: var(--radius-md); }
.lg-code code { font-family: var(--font-mono); font-size: 1.5rem; font-weight: 700; letter-spacing: 0.15em; color: #f3dfb8; }
.lg-code span { padding: 0.1rem 0.6rem; font-size: var(--fs-xs); font-weight: 700; color: #fff; background: #ffffff26; border-radius: var(--radius-pill); }
.lg-paste { display: flex; gap: 0.5rem; width: 100%; }
.lg-input { flex: 1; min-width: 0; padding: 0.55rem 0.8rem; font-family: var(--font-mono); font-size: var(--fs-sm); color: var(--c-text); background: var(--c-surface); border: 1px solid var(--c-border-strong); border-radius: var(--radius-sm); }
.lg-input:focus { border-color: var(--c-primary); box-shadow: var(--ring); outline: none; }
.lg-hint { font-size: var(--fs-xs); line-height: 1.45; color: var(--c-text-muted); }
.lg-wait, .lg-wait-line { display: inline-flex; align-items: center; gap: 0.6rem; font-size: var(--fs-sm); color: var(--c-text-muted); }
.lg-wait { padding: 1.5rem 0; justify-content: center; }
.lg-spin { width: 0.9rem; height: 0.9rem; border: 2px solid var(--c-primary-200); border-top-color: var(--c-primary); border-radius: 50%; animation: lg-spin 0.8s linear infinite; }
@keyframes lg-spin { to { transform: rotate(360deg); } }
.lg-result { display: flex; flex-direction: column; align-items: center; gap: 0.4rem; padding: 1rem 0; text-align: center; }
.lg-result h3 { margin: 0.2rem 0 0; font-size: 1.1rem; color: var(--c-ink); }
.lg-result p { margin: 0; max-width: 24rem; font-size: var(--fs-sm); color: var(--c-text-muted); }
.lg-check { display: inline-flex; align-items: center; justify-content: center; width: 3.2rem; height: 3.2rem; font-size: 1.6rem; font-weight: 800; color: #fff; border-radius: 50%; }
.lg-result.ok .lg-check { background: linear-gradient(135deg, #3aa57a, #2e7d5c); box-shadow: 0 10px 24px -8px #2e7d5c; }
.lg-result.bad .lg-check { background: linear-gradient(135deg, #e05a2b, #c9302c); box-shadow: 0 10px 24px -8px #c9302c; }
.lg-result .lg-primary { margin-top: 0.6rem; }
.lg-erro { margin: 0; padding: 0.55rem 0.8rem; font-size: var(--fs-sm); font-weight: 600; color: var(--c-danger); background: var(--c-danger-bg); border: 1px solid var(--c-danger-border); border-radius: var(--radius-md); }
.lg-foot { display: flex; align-items: center; justify-content: space-between; gap: 0.75rem; padding: 0.75rem 1.3rem; background: var(--c-surface-2); border-top: 1px solid var(--c-border); }
.lg-foot small { font-size: var(--fs-xs); color: var(--c-text-faint); }
@media (max-width: 480px) { .lg-backdrop { padding: 0; } .lg { width: 100%; height: 100%; max-height: 100%; border-radius: 0; } .lg-paste { flex-direction: column; } }
@media (prefers-reduced-motion: reduce) { .lg-spin { animation-duration: 3s; } }
</style>
