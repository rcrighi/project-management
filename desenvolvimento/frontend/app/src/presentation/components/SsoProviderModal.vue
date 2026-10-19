<script setup lang="ts">
import { useI18n } from '../i18n'
import { computed, reactive, ref, watch } from 'vue'
import type { SsoProvider, SsoProviderInput, SsoProviderType } from '@/domain/settings/Settings'
import ToggleSwitch from './ToggleSwitch.vue'
const { tr, tl } = useI18n()

const props = defineProps<{ open: boolean; provider: SsoProvider | null; saving?: boolean; error?: string }>()
const emit = defineEmits<{ close: []; save: [data: SsoProviderInput]; delete: [] }>()

const types: { value: SsoProviderType; label: string; description: string; icon: string[] }[] = [
  { value: 'ActiveDirectory', label: tl('Active Directory'), description: tl('Autenticação via LDAP em um Active Directory local.'), icon: ['M12 5c4.4 0 8-1.3 8-3s-3.6-3-8-3-8 1.3-8 3 3.6 3 8 3Z', 'M4 5v6c0 1.7 3.6 3 8 3s8-1.3 8-3V5', 'M4 11v6c0 1.7 3.6 3 8 3s8-1.3 8-3v-6'] },
  { value: 'MicrosoftEntraId', label: tl('Microsoft EntraID'), description: tl('Login via OAuth2/OIDC com um tenant do Microsoft Entra ID.'), icon: ['M3 3h8v8H3z', 'M13 3h8v8h-8z', 'M3 13h8v8H3z', 'M13 13h8v8h-8z'] },
  { value: 'Federation', label: tl('Federação'), description: tl('Federação via SAML com um provedor de identidade externo.'), icon: ['M4 5h16v14H4z', 'M4 10h16', 'M9 15h6'] },
]

const name = ref('')
const type = ref<SsoProviderType>('ActiveDirectory')
const active = ref(true)
const ad = reactive({ server: '', port: 389, useSsl: false, baseDn: '', domain: '', bindUser: '', bindPassword: '', loginAttribute: 'sAMAccountName' })
const entra = reactive({ tenantId: '', clientId: '', clientSecret: '', redirectUrl: '' })
const fed = reactive({ serviceEntityId: '', providerEntityId: '', providerLoginUrl: '', metadataUrl: '', certificate: '' })

function reset(p: SsoProvider | null) {
  name.value = p?.name ?? ''
  type.value = p?.type ?? 'ActiveDirectory'
  active.value = p?.active ?? true
  Object.assign(ad, { server: p?.activeDirectory?.server ?? '', port: p?.activeDirectory?.port ?? 389, useSsl: p?.activeDirectory?.useSsl ?? false, baseDn: p?.activeDirectory?.baseDn ?? '', domain: p?.activeDirectory?.domain ?? '', bindUser: p?.activeDirectory?.bindUser ?? '', bindPassword: '', loginAttribute: p?.activeDirectory?.loginAttribute ?? 'sAMAccountName' })
  Object.assign(entra, { tenantId: p?.entraId?.tenantId ?? '', clientId: p?.entraId?.clientId ?? '', clientSecret: '', redirectUrl: p?.entraId?.redirectUrl ?? '' })
  Object.assign(fed, { serviceEntityId: p?.federation?.serviceEntityId ?? '', providerEntityId: p?.federation?.providerEntityId ?? '', providerLoginUrl: p?.federation?.providerLoginUrl ?? '', metadataUrl: p?.federation?.metadataUrl ?? '', certificate: p?.federation?.certificate ?? '' })
}

watch(() => props.open, (open) => open && reset(props.provider), { immediate: true })

const isEdit = computed(() => props.provider !== null)

function submit() {
  emit('save', {
    name: name.value,
    type: type.value,
    active: active.value,
    activeDirectory: type.value === 'ActiveDirectory' ? { ...ad, port: ad.port || 389 } : null,
    entraId: type.value === 'MicrosoftEntraId' ? { ...entra, redirectUrl: entra.redirectUrl.trim() || null } : null,
    federation: type.value === 'Federation' ? { ...fed, metadataUrl: fed.metadataUrl.trim() || null } : null,
  })
}
</script>

<template>
  <Teleport to="body">
    <div v-if="open" class="psm-backdrop" data-test="sso-modal" @click.self="emit('close')">
      <form class="psm" novalidate @submit.prevent="submit">
        <button type="button" class="psm-x" :aria-label="tr('common.fechar')" data-test="sso-close" @click="emit('close')">
          <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M18 6 6 18" /><path d="M6 6l12 12" /></svg>
        </button>
        <div class="psm-hero">
          <span class="psm-hero-glow" aria-hidden="true" />
          <span class="psm-badge"><svg width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M10 13a5 5 0 0 0 7 0l3-3a5 5 0 0 0-7-7l-1 1" /><path d="M14 11a5 5 0 0 0-7 0l-3 3a5 5 0 0 0 7 7l1-1" /></svg></span>
          <div class="psm-hero-txt">
            <span class="psm-title">{{ isEdit ? tl('Editar provedor de SSO') : tl('Novo provedor de SSO') }}</span>
            <span class="psm-subtitle">{{ tr('ssoProviderModal.configureAIntegracaoDoSistema') }}</span>
          </div>
        </div>

        <div class="psm-body">
          <label class="psm-field"><span>{{ tr('ssoProviderModal.nomeDoProvedor') }}</span><input v-model="name" data-test="sso-name" type="text" class="psm-input" :placeholder="tr('ssoProviderModal.exAdCorporativo')" /></label>

          <div class="psm-tipos">
            <button v-for="t in types" :key="t.value" type="button" class="psm-tipo" :class="{ 'is-sel': type === t.value }" :data-test="`sso-type-${t.value}`" @click="type = t.value">
              <span class="psm-tipo-ico"><svg width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path v-for="d in t.icon" :key="d" :d="d" /></svg></span>
              <span class="psm-tipo-txt"><strong>{{ t.label }}</strong><span>{{ t.description }}</span></span>
            </button>
          </div>

          <template v-if="type === 'ActiveDirectory'">
            <div class="psm-grid">
              <label class="psm-field"><span>{{ tr('ssoProviderModal.servidor') }}</span><input v-model="ad.server" data-test="ad-server" type="text" class="psm-input" :placeholder="tr('ssoProviderModal.ldapAdEmpresaLocal')" /></label>
              <label class="psm-field"><span>{{ tr('ssoProviderModal.porta') }}</span><input v-model.number="ad.port" type="number" class="psm-input" placeholder="389" /></label>
            </div>
            <label class="psm-field"><span>{{ tr('ssoProviderModal.baseDn') }}</span><input v-model="ad.baseDn" type="text" class="psm-input" :placeholder="tr('ssoProviderModal.dcEmpresaDcLocal')" /></label>
            <div class="psm-grid psm-grid--eq">
              <label class="psm-field"><span>{{ tr('ssoProviderModal.dominio') }}</span><input v-model="ad.domain" type="text" class="psm-input" :placeholder="tr('ssoProviderModal.empresaLocal')" /></label>
              <label class="psm-field"><span>{{ tr('ssoProviderModal.atributoDeLogin') }}</span><input v-model="ad.loginAttribute" type="text" class="psm-input" :placeholder="tr('ssoProviderModal.samaccountname')" /></label>
            </div>
            <div class="psm-grid psm-grid--eq">
              <label class="psm-field"><span>{{ tr('ssoProviderModal.usuarioDeBind') }}</span><input v-model="ad.bindUser" type="text" class="psm-input" /></label>
              <label class="psm-field"><span>{{ tr('ssoProviderModal.senhaDeBind') }} <em v-if="isEdit">{{ tr('ssoProviderModal.deixeEmBrancoParaManter') }}</em></span><input v-model="ad.bindPassword" data-test="ad-password" type="password" class="psm-input" autocomplete="new-password" /></label>
            </div>
            <ToggleSwitch v-model="ad.useSsl" :label="tr('ssoProviderModal.usarSslLdaps')" />
          </template>

          <template v-else-if="type === 'MicrosoftEntraId'">
            <label class="psm-field"><span>{{ tr('ssoProviderModal.tenantId') }}</span><input v-model="entra.tenantId" type="text" class="psm-input" /></label>
            <label class="psm-field"><span>{{ tr('ssoProviderModal.clientId') }}</span><input v-model="entra.clientId" type="text" class="psm-input" /></label>
            <label class="psm-field"><span>{{ tr('ssoProviderModal.clientSecret') }} <em v-if="isEdit">{{ tr('ssoProviderModal.deixeEmBrancoParaManter') }}</em></span><input v-model="entra.clientSecret" type="password" class="psm-input" autocomplete="new-password" /></label>
            <label class="psm-field"><span>{{ tr('ssoProviderModal.urlDeRedirecionamento') }} <em>{{ tr('common.opcional') }}</em></span><input v-model="entra.redirectUrl" type="text" class="psm-input" /></label>
          </template>

          <template v-else>
            <label class="psm-field"><span>{{ tr('ssoProviderModal.entityIdDoServico') }}</span><input v-model="fed.serviceEntityId" type="text" class="psm-input" /></label>
            <label class="psm-field"><span>{{ tr('ssoProviderModal.entityIdDoProvedor') }}</span><input v-model="fed.providerEntityId" type="text" class="psm-input" /></label>
            <label class="psm-field"><span>{{ tr('ssoProviderModal.urlDeLoginDoProvedor') }}</span><input v-model="fed.providerLoginUrl" type="text" class="psm-input" /></label>
            <label class="psm-field"><span>{{ tr('ssoProviderModal.urlDeMetadados') }} <em>{{ tr('common.opcional') }}</em></span><input v-model="fed.metadataUrl" type="text" class="psm-input" /></label>
            <label class="psm-field"><span>{{ tr('ssoProviderModal.certificado') }}</span><textarea v-model="fed.certificate" rows="4" class="psm-input psm-textarea" /></label>
          </template>

          <ToggleSwitch v-model="active" :label="tr('ssoProviderModal.provedorAtivo')" />
          <p v-if="error" class="psm-erro" role="alert" data-test="sso-error">{{ error }}</p>
        </div>

        <div class="psm-footer">
          <button v-if="isEdit" type="button" class="psm-link-danger" data-test="sso-delete" @click="emit('delete')">{{ tr('ssoProviderModal.excluirProvedor') }}</button>
          <span v-else class="psm-footer-sp" />
          <button type="button" class="app-btn app-btn--outline" @click="emit('close')">{{ tr('common.cancelar') }}</button>
          <button type="submit" class="app-btn app-btn--primary" data-test="sso-save" :disabled="saving">{{ saving ? tl('Salvando...') : tl('Salvar') }}</button>
        </div>
      </form>
    </div>
  </Teleport>
</template>

<style scoped>
.psm-backdrop { position: fixed; inset: 0; z-index: 84; display: flex; align-items: center; justify-content: center; padding: 1rem; background-color: #1515158c; backdrop-filter: blur(3px); }
.psm { position: relative; display: flex; flex-direction: column; width: min(38rem, 100vw - 2rem); max-height: calc(100vh - 3rem); overflow: hidden; background-color: var(--c-surface); border: 1px solid var(--c-border); border-radius: var(--radius-lg); box-shadow: var(--shadow-lg); }
.psm-x { position: absolute; top: 0.7rem; right: 0.7rem; z-index: 1; display: inline-flex; align-items: center; justify-content: center; width: 1.9rem; height: 1.9rem; color: #fff; cursor: pointer; background-color: #ffffff2e; border: none; border-radius: 50%; }
.psm-x:hover { background-color: #ffffff4d; }
.psm-hero { position: relative; display: flex; flex: none; align-items: center; gap: 0.9rem; padding: 1.1rem 1.35rem; overflow: hidden; color: #fff; background: linear-gradient(135deg, #6e3f75 0%, #d6b98c 100%); }
.psm-hero-glow { position: absolute; top: -5rem; right: -2rem; width: 13rem; height: 13rem; pointer-events: none; background: radial-gradient(circle, #fff3 0%, #fff0 70%); }
.psm-badge { position: relative; display: inline-flex; flex: none; align-items: center; justify-content: center; width: 2.5rem; height: 2.5rem; background-color: #ffffff26; border: 1px solid #ffffff59; border-radius: var(--radius-md); box-shadow: 0 0 0 5px #ffffff1f; }
.psm-hero-txt { position: relative; display: flex; flex-direction: column; gap: 0.15rem; min-width: 0; }
.psm-title { font-size: 1rem; font-weight: 800; }
.psm-subtitle { font-size: 0.75rem; color: #ffffffde; }
.psm-body { display: flex; flex: auto; flex-direction: column; gap: 0.9rem; min-height: 0; padding: 1.1rem 1.35rem; overflow-y: auto; }
.psm-tipos { display: grid; grid-template-columns: 1fr; gap: 0.5rem; }
.psm-tipo { display: flex; align-items: center; gap: 0.6rem; padding: 0.6rem 0.7rem; text-align: left; color: var(--c-text); cursor: pointer; background-color: var(--c-surface); border: 1px solid var(--c-border-strong); border-radius: var(--radius-md); transition: border-color var(--dur-1) var(--ease), background-color var(--dur-1) var(--ease); }
.psm-tipo:hover { background-color: var(--c-surface-2); border-color: var(--c-primary); }
.psm-tipo.is-sel { border-color: var(--c-primary); box-shadow: var(--ring); }
.psm-tipo-ico { display: inline-flex; flex: none; align-items: center; justify-content: center; width: 2rem; height: 2rem; color: var(--c-primary); background-color: var(--c-primary-50); border-radius: var(--radius-sm); }
.psm-tipo-txt { display: flex; flex-direction: column; gap: 0.1rem; min-width: 0; }
.psm-tipo-txt strong { font-size: 0.82rem; }
.psm-tipo-txt span { font-size: 0.68rem; line-height: 1.35; color: var(--c-text-muted); }
.psm-grid { display: grid; grid-template-columns: 2fr 1fr; gap: 0.6rem; }
.psm-grid--eq { grid-template-columns: 1fr 1fr; }
.psm-field { display: flex; flex-direction: column; gap: 0.3rem; font-size: 0.75rem; font-weight: 600; color: var(--c-text-muted); }
.psm-field em { font-style: normal; font-weight: 500; color: var(--c-text-faint); }
.psm-input { width: 100%; box-sizing: border-box; padding: 0.55rem 0.7rem; font-family: inherit; font-size: 0.85rem; color: var(--c-text); background-color: var(--c-surface); border: 1px solid var(--c-border-strong); border-radius: var(--radius-sm); }
.psm-input:focus { border-color: var(--c-primary); box-shadow: var(--ring); outline: none; }
.psm-textarea { resize: vertical; font-family: var(--font-mono); }
.psm-erro { margin: 0; font-size: 0.78rem; font-weight: 600; color: var(--c-danger); }
.psm-footer { display: flex; flex: none; align-items: center; gap: var(--space-3); padding: var(--space-3) var(--space-4); background-color: var(--c-surface); border-top: 1px solid var(--c-border); }
.psm-footer-sp { flex: auto; }
.psm-link-danger { flex: auto; padding: 0; font: inherit; font-size: 0.78rem; font-weight: 600; text-align: left; text-decoration: underline; color: var(--c-danger); cursor: pointer; background: none; border: none; }
.psm-link-danger:hover { color: var(--c-danger-solid); }
@media (max-width: 560px) { .psm-grid, .psm-grid--eq { grid-template-columns: 1fr; } }
</style>
