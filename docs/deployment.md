# Deployment and rollback

Use the [build guide](../tools/README.md) for a local package or download a verified release. The ZIP contains two plugin directories under `addons/counterstrikesharp/plugins/`, validated meshes in `maps/`, guides, examples and license files. It does not contain shared API DLLs or active route drafts.

1. Stop any running trial and archive the previous plugin directories, configuration, routes and custom meshes outside `serverfiles`.
2. Install both plugins from the same package as the game server owner. Keep live settings and drafts. Avoid running a separate copy of BotNav alongside navigation.
3. After the server loads, verify `css_zrtools_status`, `css_zrnavstatus` and the admin menu. Check the console for any plugin load failures. Run a [solo test](../navigation/README.md#one-bot-test) on an empty test server.
4. To roll back, stop the test and restore the previous plugin pair and meshes together. Restore configuration from backup only if it was changed. Verify ownership and repeat the health checks.

## Startup

CS2Fixes can load after CounterStrikeSharp discovers ZR Tools. The core waits for the native module, resolves the symbols and installs hooks. It retries the SimpleAdmin menu while the API is unavailable. Invalid symbols or layouts keep hooks inactive. Reloading resets temporary immunity.

## Ansible

The ZE playbook reads the latest published GitHub release and verifies its asset digest. It installs the expected runtime files and seeds missing drafts without replacing active edits. A local build, push or successful CI run alone does not update the deployed release.

## Configuration

See [core configuration](../Core/README.md) and [server audio](../Admin/README.md#server-side-map-sound-limits). Stripper entity changes and the optional direct door sound limits are independent.
