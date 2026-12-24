interface ImportMetaEnv {
  /** Application name, set by `vite.config.ts` (RG-APP-01, ADR-0006). */
  readonly VITE_APP_NAME?: string;
  /** Icon of the top band: the application's logo when the build got one (H94). */
  readonly VITE_APP_ICON?: string;
}
