import type {
  GeneralSettings, LoginType, PublicSettings, SecuritySettings, SsoProvider, SsoProviderInput, SystemSettings,
} from '@/domain/settings/Settings'
import type { SettingsRepository } from '@/domain/settings/SettingsRepository'
import { validateGeneral, validateSecurity, validateSsoProvider } from '@/domain/settings/SettingsRules'

export class GetSettings {
  constructor(private readonly repository: SettingsRepository) {}
  execute(): Promise<SystemSettings> {
    return this.repository.get()
  }
}

export class GetPublicSettings {
  constructor(private readonly repository: SettingsRepository) {}
  execute(): Promise<PublicSettings> {
    return this.repository.getPublic()
  }
}

export class UpdateGeneralSettings {
  constructor(private readonly repository: SettingsRepository) {}
  async execute(data: GeneralSettings): Promise<GeneralSettings> {
    return this.repository.updateGeneral(validateGeneral(data))
  }
}

export class UpdateLoginSettings {
  constructor(private readonly repository: SettingsRepository) {}
  async execute(loginType: LoginType, backgroundImageUrl: string | null): Promise<void> {
    return this.repository.updateLogin(loginType, backgroundImageUrl?.trim() || null)
  }
}

export class UpdateSecuritySettings {
  constructor(private readonly repository: SettingsRepository) {}
  async execute(data: SecuritySettings): Promise<SecuritySettings> {
    return this.repository.updateSecurity(validateSecurity(data))
  }
}

/** Cria o provedor quando `id` é nulo; caso contrário atualiza. */
export class SaveSsoProvider {
  constructor(private readonly repository: SettingsRepository) {}
  async execute(id: string | null, data: SsoProviderInput): Promise<SsoProvider> {
    const valid = validateSsoProvider(data, id === null)
    return id === null ? this.repository.createProvider(valid) : this.repository.updateProvider(id, valid)
  }
}

export class DeleteSsoProvider {
  constructor(private readonly repository: SettingsRepository) {}
  execute(id: string): Promise<void> {
    return this.repository.deleteProvider(id)
  }
}
