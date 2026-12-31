## v3.0.2-pre.3 (prerelease)

Changes since v3.0.2-pre.2:

- Bump the ktsu group with 1 update (dependabot[bot])

## v3.0.2-pre.2 (prerelease)

Changes since v3.0.2-pre.1:

- Bump the ktsu group with 2 updates (dependabot[bot])

## v3.0.2-pre.1 (prerelease)

Changes since v3.0.1:

- Bump Polyfill from 12.1.0 to 12.2.0 (dependabot[bot])
- Bump the ktsu group with 11 updates (dependabot[bot])

## v3.0.1 (patch)

Changes since v3.0.0:

- Fail a test run whose test host crashed instead of retrying it as a coverage flake [patch] (Claude)

## v3.0.1-pre.1 (prerelease)

Changes since v3.0.0:

- Bump the ktsu group with 9 updates (dependabot[bot])

## v3.0.0 (major)

Changes since v2.0.0:

- Merge main into claude/retire-winget-162 (Claude)
- Project the diff's lines with Select before the loop (Claude)
- Find an iOS head named like a demo or sample [patch] (Claude)
- Count a one-line member's body or initializer edit as a patch, not an API change [patch] (Claude)
- Document the ios commands, iOS secrets and iOS jobs in the README [patch] (Claude)
- [major] Retire Winget publishing (Claude)
- Delete the release tag when gh release create fails [minor] (Claude)
- Move the platform-suffix check out of FromProject (Claude)
- [patch] Report ktsu.Sdk.Android and ktsu.Sdk.Web projects as apps in the Ships column (Claude)
- Select the pinned Xcode exactly and restore the previous one afterwards [patch] (Claude)
- Analyse the root commit when a repository has no version tags [patch] (Claude)
- Publish a multi-targeted executable for its neutral framework [patch] (Claude)
- Detect multi-targeted iOS app heads and build them for the iOS framework [patch] (Claude)
- Tear down the iOS signing keychain and profile after packaging [patch] (Claude)
- Read winget's executable and alias from the app beside a same-named library [patch] (Claude)
- Diff an X.Y.0 promoted from a prerelease against the previous stable release [patch] (Claude)
- Version a multi-line public property, an indexer or an operator as minor [patch] (#345) (matt-edmondson)
- Resolve a relative --project against the workspace in the ios package dry run [patch] (#344) (matt-edmondson)
- Read rc1, alpha.beta.1 and dev tags as prereleases in the changelog [patch] (#323) (matt-edmondson)
- Accept --dry-run on ios build, package and upload [minor] (#334) (matt-edmondson)
- Read a template link followed by a period or .git as the repository it names [patch] (#313) (matt-edmondson)
- Count a project as supporting only when the keyword starts a word of its name [patch] (#314) (matt-edmondson)
- Skip pull request runs when reading a repository's profile Status [patch] (#315) (matt-edmondson)
- Count KtsuBuild's own metadata commit as automation [patch] (#316) (matt-edmondson)
- Detect public API changes by shape, and leave test code out [patch] (#317) (matt-edmondson)
- Resolve a relative iOS --project against the workspace [patch] (#318) (matt-edmondson)
- Classify a head whose TFM comes from ktsu.Sdk.iOS as iOS [patch] (#319) (matt-edmondson)
- Keep earlier prerelease series' notes when a new series starts [patch] (#324) (matt-edmondson)
- Quote free text in the winget locale manifest [patch] (#325) (matt-edmondson)
- Pass iOS signing passwords as separate arguments [patch] (#326) (matt-edmondson)
- Delete the test filter when every test project is excluded [patch] (#328) (matt-edmondson)
- Escape commas and semicolons in the iOS signing identity and profile name [patch] (#329) (matt-edmondson)
- Restore a developer's own App Store Connect key after ios upload [patch] (#330) (matt-edmondson)
- Write version bump and version show diagnostics to standard error [patch] (#331) (matt-edmondson)
- Empty staging and each publish folder before a release [patch] (#332) (matt-edmondson)
- Pack only the projects in the solution [patch] (#333) (matt-edmondson)
- Apply the pinned Xcode and iOS workload before ios build and the ci iOS build [minor] (#335) (matt-edmondson)
- Skip benchmarks, examples and SDK-only test projects in winget library detection [patch] (#301) (matt-edmondson)
- Stop scanning for .csx files in BuildConfigurationProvider, and obsolete its copies of the rule [minor] (#307) (matt-edmondson)
- Fall back to GH_TOKEN when GITHUB_TOKEN is empty, and never clear GH_TOKEN [patch] (#293) (matt-edmondson)
- Fail ios upload when signing is available but no .ipa is found [patch] (#294) (matt-edmondson)
- Add --bundle-id to ios package [minor] (#295) (matt-edmondson)
- Report a process that can't start as a failed run, so a missing gh means an unofficial build [patch] (#298) (matt-edmondson)
- Read a literal OutputType and IsPackable false in the Ships column [patch] (#299) (matt-edmondson)
- Skip unlisted versions in the profile's Stable badge and latest-SDK check [patch] (#304) (matt-edmondson)
- Keep the version moving forward after a tag with any prerelease label [patch] (#308) (matt-edmondson)
- Fail winget upload when gh fails or no manifests exist, and run gh in the workspace [minor] (#309) (matt-edmondson)
- Warn when a profile readme --only name produces no row, and say why [patch] (#291) (matt-edmondson)
- Recognise the main project from the GitHub repository name, ignoring case and trailing slashes [minor] (#290) (matt-edmondson)
- Leave benchmark, sample, example and demo libraries out of the pack [patch] (#284) (matt-edmondson)
- Use the project's WinGetCommandAlias in the winget manifests [patch] (#283) (matt-edmondson)
- Show a timed-out or startup-failed CI run as failing on the profile [patch] (#282) (matt-edmondson)
- Recognise MSTest.Sdk and Microsoft.NET.Test.Sdk test projects by content [patch] (Claude)
- Pass the test context's cancellation token in the per-feed publish tests (Claude)
- Pass the test context's cancellation token in the winget license tests (Claude)
- Pass the test context's cancellation token in the --only preview tests (Claude)
- Gate each package feed on its own credential and warn when one is skipped [patch] (Claude)
- Take the winget License and Copyright from LICENSE.md and COPYRIGHT.md [patch] (Claude)
- Print the rows instead of overwriting the README when --only narrows a run [patch] (Claude)
- Advance the glob index in a while loop rather than the for body (Claude)
- Let a **/ glob segment match zero directories [patch] (Claude)
- Take only v-prefixed semantic version tags as releases [patch] (matt-edmondson)
- Escape angle brackets in changelog subjects outside code spans [patch] (matt-edmondson)
- docs: document --version-bump on the release command (matt-edmondson)
- fix: honor --version-bump in the release command [patch] (matt-edmondson)
- Print each log line once instead of again through a console logging provider [patch] (Claude)
- Pass the test context's cancellation token in the author email test (Claude)
- Link changelog authors by GitHub login, not display name [minor] (Claude)
- [minor] Keep a repository's own license instead of overwriting it with MIT (Claude)
- Merge remote-tracking branch 'origin/main' into fix/215-absolute-workspace (Claude)
- Report the marketing version substitution from the library so it is covered by tests (Claude)
- Pass the test context's cancellation token in the test-argument capture helpers (Claude)
- Pass the test context's cancellation token in the iOS short version test (Claude)
- Pass the test context's cancellation token in the build retry test (Claude)
- Stamp the numeric core of the computed version as the iOS marketing version [patch] (Claude)
- Make the failed-build retry actually verbose instead of repeating the quiet rebuild [patch] (Claude)
- Fail the release when a project fails to pack instead of only warning [patch] (Claude)
- Compare relative-workspace test paths as the process directory reports them (Claude)
- Make a relative --workspace absolute so paths are not resolved twice [patch] (Claude)
- Reject an unknown --version-bump instead of publishing the detected version [patch] (Claude)
- Fail profile readme instead of writing it without a table when the org listing fails [patch] (Claude)
- Keep an existing COPYRIGHT.md instead of rewriting it from the clock [patch] (matt-edmondson)
- Pass the test's cancellation token when writing a project file in the release tests (Claude)
- Pass the test's cancellation token in the new release tests (Claude)
- Resolve release changelog paths against the workspace [patch] (Claude)
- Write an already-released version's changelog entry once (matt-edmondson)
- Show the last completed ci.yml run in the profile Status column (Claude)
- Release a prerelease of X.Y.0 as X.Y.0 on a Minor or Major bump (Claude)
- Match template links to repositories ignoring case, as GitHub does (Claude)
- Keep TAGS.md topics within GitHub's rules so one bad tag cannot block the update (Claude)
- Read every page of releases so a run of prereleases cannot hide the stable one (Claude)
- Accept OperationCanceledException from a cancelled ProcessRunner run (Claude)
- Accept OperationCanceledException from a cancelled ProcessRunner run (Claude)
- Move CI onto the shared ci-shared.yml pipeline (Claude)
- Fall back to an empty commit list in the changelog test's range lookup (Claude)
- Diff a -pre.1 changelog entry against the previous tag, not the stable release after it [patch] (Claude)
- Match bot patterns against the author, so human commits mentioning GitHub still count [patch] (Claude)
- Strip only a trailing .git from the remote URL, so ktsu-dev/.github no longer parses as ktsu-dev/hub [patch] (matt-edmondson)
- Test that ci passes --version-bump to the metadata stage (matt-edmondson)
- Apply a forced --version-bump to the version ci publishes (matt-edmondson)
- Sort -alpha, -beta and -rc tags below their release (matt-edmondson)
- Keep changelog subjects and authors intact when a commit subject contains '|' (Claude)
- Address the two SonarCloud findings on this PR's own new code (matt-edmondson)
- Fix two ProcessRunnerTests that only failed off Linux (matt-edmondson)
- [minor] Delegate process execution to ktsu.RunCommand (matt-edmondson)
- fix: warn when a gh api call fails instead of reading it as no data [patch] (Claude)
- fix: count every page of commits in the activity window [patch] (Claude)
- Require the token at the call site, not an overload away (matt-edmondson)
- Run the new handler tests under the test's own token (matt-edmondson)
- Test the tool's command handlers directly [patch] (matt-edmondson)
- Read build status from the shared CI caller (matt-edmondson)
- Gate Dependabot auto-merge on CI actually being green (Claude)
- fix: choose the repo's main project for Winget metadata, not an arbitrary csproj [patch] (Claude)
- fix: stop publishing RID zips for demo, sample and test projects [minor] (Claude)
- fix: report a bare platform SDK as shipping an app, not a library [patch] (matt-edmondson)
- Recognize every executable ktsu.Sdk suffix, not just .App and .Ios [patch] (Claude)
- ci: hold the blocking quality gate at the release, not at every pull request [patch] (Claude)
- ci: adopt the consolidated .NET workflow [patch] (Claude)
- Fix `test all` running platform-incompatible projects it just logged as skipped (Claude)
- Recognize the multi-\<Sdk Name\> project form as executable/test (Claude)
- feat: fail when the profile template promotes a retired repository [minor] (matt-edmondson)
- feat: trade the prerelease, winget, and README columns for stars [minor] (matt-edmondson)
- fix: clear the remaining analyzer findings on the profile code [patch] (matt-edmondson)
- fix: address the review findings on the profile generator [patch] (matt-edmondson)
- feat: report what each repository ships and which SDK it pins [minor] (matt-edmondson)
- feat: generate the organization profile README [minor] (matt-edmondson)
- fix: merge every test project's coverage instead of picking one [minor] (matt-edmondson)
- fix: write the git identity locally instead of machine-wide [minor] (matt-edmondson)
- ci: make the SonarQube quality gate opt in [patch] (matt-edmondson)
- ci: adopt the unified dotnet workflow [patch] (matt-edmondson)
- fix: report an --exclude that matched nothing at information level [patch] (matt-edmondson)
- feat: add --exclude to test all [minor] (matt-edmondson)
- fix: run test all in one invocation and ask the Sdk for the host runtime [minor] (matt-edmondson)
- docs: document test all, and name platforms as readers expect [patch] (matt-edmondson)
- feat: add test all, which tests against the host runtime only [minor] (matt-edmondson)
- feat: allow a test run to pin the host runtime [minor] (matt-edmondson)
- docs: plan the host runtime test command (matt-edmondson)
- fix: select the test project with --project instead of a positional path [patch] (matt-edmondson)
- docs: document --no-build and the release target [patch] (matt-edmondson)
- fix: release the commit that carries the version [patch] (matt-edmondson)
- feat: add --no-build to test run [minor] (matt-edmondson)
- docs: plan the no-build option and the release target fix (matt-edmondson)
- refactor: split preparation from version resolution to preserve ci ordering [patch] (matt-edmondson)
- refactor: extract the CI pipeline stages into a service [minor] (matt-edmondson)
- docs: plan the pipeline extraction (matt-edmondson)
- docs: document the ci skip flags [patch] (matt-edmondson)
- feat: add --no-test and --no-release to the ci command [minor] (matt-edmondson)
- refactor: extract the CI release decision behind a tested seam [patch] (matt-edmondson)
- docs: plan the ci skip flags (matt-edmondson)
- docs: document the test commands and --no-test [patch] (matt-edmondson)
- feat: add --no-test to the build command [minor] (matt-edmondson)
- feat: add the test list and test run commands [minor] (matt-edmondson)
- fix: reject empty project path and strengthen TestProjectAsync test assertions [patch] (matt-edmondson)
- feat: run a single test project with coverage [minor] (matt-edmondson)
- fix: strengthen host-filtering regression test and use StringAssert [patch] (matt-edmondson)
- feat: list test projects with their platform [minor] (matt-edmondson)
- docs: plan the scoped test commands (matt-edmondson)
- fix: stop forks rewriting the copyright holder [patch] (matt-edmondson)
- docs: scope build badge to the default branch (matt-edmondson)
- docs: correct README, DESCRIPTION and TAGS metadata (matt-edmondson)
- [patch] Run build and test when the version increment is Skip (matt-edmondson)
- Fix nullability handling in GitHubActionsOutput.Write method (matt-edmondson)
- Update copyright notices and enhance GitHub Actions output handling (matt-edmondson)
- Sync .runsettings (KtsuTools)
- Sync .editorconfig (KtsuTools)
- Sync .gitattributes (KtsuTools)
- Sync global.json (KtsuTools)
- Sync .github\workflows\dotnet.yml (KtsuTools)
- Sync global.json (KtsuTools)
- [patch] Run CI from the installed KtsuBuild tool instead of a source clone (matt-edmondson)

## v2.26.0 (minor)

Changes since v2.25.0:

- Project the diff's lines with Select before the loop (Claude)
- Find an iOS head named like a demo or sample [patch] (Claude)
- Count a one-line member's body or initializer edit as a patch, not an API change [patch] (Claude)
- Document the ios commands, iOS secrets and iOS jobs in the README [patch] (Claude)
- Delete the release tag when gh release create fails [minor] (Claude)
- Move the platform-suffix check out of FromProject (Claude)
- [patch] Report ktsu.Sdk.Android and ktsu.Sdk.Web projects as apps in the Ships column (Claude)
- Select the pinned Xcode exactly and restore the previous one afterwards [patch] (Claude)
- Analyse the root commit when a repository has no version tags [patch] (Claude)
- Publish a multi-targeted executable for its neutral framework [patch] (Claude)
- Detect multi-targeted iOS app heads and build them for the iOS framework [patch] (Claude)
- Tear down the iOS signing keychain and profile after packaging [patch] (Claude)
- Read winget's executable and alias from the app beside a same-named library [patch] (Claude)
- Diff an X.Y.0 promoted from a prerelease against the previous stable release [patch] (Claude)
- Version a multi-line public property, an indexer or an operator as minor [patch] (#345) (matt-edmondson)
- Resolve a relative --project against the workspace in the ios package dry run [patch] (#344) (matt-edmondson)

## v2.25.6-pre.2 (prerelease)

Changes since v2.25.6-pre.1:

- Bump Polyfill from 12.0.0 to 12.1.0 (dependabot[bot])

## v2.25.6-pre.1 (prerelease)

Changes since v2.25.5:

- Bump YamlDotNet from 18.1.1 to 18.1.2 (dependabot[bot])
- Bump the ktsu group with 2 updates (dependabot[bot])

## v2.25.5 (patch)

Changes since v2.25.4:

- Move the platform-suffix check out of FromProject (Claude)
- [patch] Report ktsu.Sdk.Android and ktsu.Sdk.Web projects as apps in the Ships column (Claude)
- Select the pinned Xcode exactly and restore the previous one afterwards [patch] (Claude)
- Analyse the root commit when a repository has no version tags [patch] (Claude)
- Publish a multi-targeted executable for its neutral framework [patch] (Claude)

## v2.25.4 (patch)

Changes since v2.25.3:

- Detect multi-targeted iOS app heads and build them for the iOS framework [patch] (Claude)
- Tear down the iOS signing keychain and profile after packaging [patch] (Claude)

## v2.25.3 (patch)

Changes since v2.25.2:

- Read winget's executable and alias from the app beside a same-named library [patch] (Claude)

## v2.25.2 (patch)

Changes since v2.25.1:

- Diff an X.Y.0 promoted from a prerelease against the previous stable release [patch] (Claude)

## v2.25.1 (patch)

Changes since v2.25.0:

- Version a multi-line public property, an indexer or an operator as minor [patch] (#345) (matt-edmondson)
- Resolve a relative --project against the workspace in the ios package dry run [patch] (#344) (matt-edmondson)

## v2.25.1-pre.4 (prerelease)

Changes since v2.25.1-pre.3:

- Bump System.CommandLine from 3.0.0 to 3.0.1 (dependabot[bot])
- Bump the microsoft group with 4 updates (dependabot[bot])

## v2.25.1-pre.3 (prerelease)

Changes since v2.25.1-pre.2:

- Bump YamlDotNet from 18.1.0 to 18.1.1 (dependabot[bot])

## v2.25.1-pre.2 (prerelease)

Changes since v2.25.1-pre.1:

- Bump Polyfill from 11.4.5 to 12.0.0 (dependabot[bot])

## v2.25.1-pre.1 (prerelease)

Changes since v2.25.0:

- Bump the ktsu group with 12 updates (dependabot[bot])

## v2.25.0 (minor)

Changes since v2.24.0:

- Read rc1, alpha.beta.1 and dev tags as prereleases in the changelog [patch] (#323) (matt-edmondson)
- Accept --dry-run on ios build, package and upload [minor] (#334) (matt-edmondson)

## v2.24.0 (minor)

Changes since v2.23.0:

- Read a template link followed by a period or .git as the repository it names [patch] (#313) (matt-edmondson)
- Count a project as supporting only when the keyword starts a word of its name [patch] (#314) (matt-edmondson)
- Skip pull request runs when reading a repository's profile Status [patch] (#315) (matt-edmondson)
- Count KtsuBuild's own metadata commit as automation [patch] (#316) (matt-edmondson)
- Detect public API changes by shape, and leave test code out [patch] (#317) (matt-edmondson)
- Resolve a relative iOS --project against the workspace [patch] (#318) (matt-edmondson)
- Classify a head whose TFM comes from ktsu.Sdk.iOS as iOS [patch] (#319) (matt-edmondson)
- Keep earlier prerelease series' notes when a new series starts [patch] (#324) (matt-edmondson)
- Quote free text in the winget locale manifest [patch] (#325) (matt-edmondson)
- Pass iOS signing passwords as separate arguments [patch] (#326) (matt-edmondson)
- Delete the test filter when every test project is excluded [patch] (#328) (matt-edmondson)
- Escape commas and semicolons in the iOS signing identity and profile name [patch] (#329) (matt-edmondson)
- Restore a developer's own App Store Connect key after ios upload [patch] (#330) (matt-edmondson)
- Write version bump and version show diagnostics to standard error [patch] (#331) (matt-edmondson)
- Empty staging and each publish folder before a release [patch] (#332) (matt-edmondson)
- Pack only the projects in the solution [patch] (#333) (matt-edmondson)
- Apply the pinned Xcode and iOS workload before ios build and the ci iOS build [minor] (#335) (matt-edmondson)
- Skip benchmarks, examples and SDK-only test projects in winget library detection [patch] (#301) (matt-edmondson)

## v2.23.2-pre.2 (prerelease)

Changes since v2.23.2-pre.1:

- Bump MSTest.Sdk from 4.5.2 to 4.5.3 (dependabot[bot])

## v2.23.2-pre.1 (prerelease)

Changes since v2.23.1:

- Bump System.CommandLine from 2.0.14 to 3.0.0 (dependabot[bot])
- Bump the microsoft group with 4 updates (dependabot[bot])
- Bump the ktsu group with 11 updates (dependabot[bot])

## v2.23.1 (patch)

Changes since v2.23.0:

- Skip benchmarks, examples and SDK-only test projects in winget library detection [patch] (#301) (matt-edmondson)

## v2.23.0 (minor)

Changes since v2.22.0:

- Stop scanning for .csx files in BuildConfigurationProvider, and obsolete its copies of the rule [minor] (#307) (matt-edmondson)

## v2.22.0 (minor)

Changes since v2.21.0:

- Fall back to GH_TOKEN when GITHUB_TOKEN is empty, and never clear GH_TOKEN [patch] (#293) (matt-edmondson)
- Fail ios upload when signing is available but no .ipa is found [patch] (#294) (matt-edmondson)
- Add --bundle-id to ios package [minor] (#295) (matt-edmondson)
- Report a process that can't start as a failed run, so a missing gh means an unofficial build [patch] (#298) (matt-edmondson)
- Read a literal OutputType and IsPackable false in the Ships column [patch] (#299) (matt-edmondson)
- Skip unlisted versions in the profile's Stable badge and latest-SDK check [patch] (#304) (matt-edmondson)
- Keep the version moving forward after a tag with any prerelease label [patch] (#308) (matt-edmondson)
- Fail winget upload when gh fails or no manifests exist, and run gh in the workspace [minor] (#309) (matt-edmondson)
- Warn when a profile readme --only name produces no row, and say why [patch] (#291) (matt-edmondson)
- Recognise the main project from the GitHub repository name, ignoring case and trailing slashes [minor] (#290) (matt-edmondson)
- Leave benchmark, sample, example and demo libraries out of the pack [patch] (#284) (matt-edmondson)
- Use the project's WinGetCommandAlias in the winget manifests [patch] (#283) (matt-edmondson)
- Show a timed-out or startup-failed CI run as failing on the profile [patch] (#282) (matt-edmondson)
- Recognise MSTest.Sdk and Microsoft.NET.Test.Sdk test projects by content [patch] (Claude)
- Pass the test context's cancellation token in the per-feed publish tests (Claude)
- Pass the test context's cancellation token in the winget license tests (Claude)
- Pass the test context's cancellation token in the --only preview tests (Claude)
- Gate each package feed on its own credential and warn when one is skipped [patch] (Claude)
- Take the winget License and Copyright from LICENSE.md and COPYRIGHT.md [patch] (Claude)
- Print the rows instead of overwriting the README when --only narrows a run [patch] (Claude)
- Advance the glob index in a while loop rather than the for body (Claude)
- Let a **/ glob segment match zero directories [patch] (Claude)
- Take only v-prefixed semantic version tags as releases [patch] (matt-edmondson)
- Escape angle brackets in changelog subjects outside code spans [patch] (matt-edmondson)
- docs: document --version-bump on the release command (matt-edmondson)
- fix: honor --version-bump in the release command [patch] (matt-edmondson)

## v2.21.3 (patch)

Changes since v2.21.2:

- Recognise MSTest.Sdk and Microsoft.NET.Test.Sdk test projects by content [patch] (Claude)
- Pass the test context's cancellation token in the per-feed publish tests (Claude)
- Pass the test context's cancellation token in the winget license tests (Claude)
- Pass the test context's cancellation token in the --only preview tests (Claude)
- Gate each package feed on its own credential and warn when one is skipped [patch] (Claude)
- Take the winget License and Copyright from LICENSE.md and COPYRIGHT.md [patch] (Claude)
- Print the rows instead of overwriting the README when --only narrows a run [patch] (Claude)

## v2.21.3-pre.2 (prerelease)

Changes since v2.21.3-pre.1:

- Bump MSTest.Sdk from 4.5.1 to 4.5.2 (dependabot[bot])

## v2.21.3-pre.1 (prerelease)

Changes since v2.21.2:

- Bump System.CommandLine from 2.0.13 to 2.0.14 (dependabot[bot])
- Bump the microsoft group with 4 updates (dependabot[bot])

## v2.21.2 (patch)

Changes since v2.21.1:

- Advance the glob index in a while loop rather than the for body (Claude)
- Let a **/ glob segment match zero directories [patch] (Claude)
- Take only v-prefixed semantic version tags as releases [patch] (matt-edmondson)
- Escape angle brackets in changelog subjects outside code spans [patch] (matt-edmondson)

## v2.21.2-pre.1 (prerelease)

Changes since v2.21.1:

- Bump Microsoft.Extensions.DependencyInjection and 3 others (dependabot[bot])
- Bump ktsu.Semantics.Paths from 5.12.0 to 5.12.1 (dependabot[bot])
- Bump Polyfill from 11.4.4 to 11.4.5 (dependabot[bot])
- Bump the system group with 1 update (dependabot[bot])

## v2.21.1 (patch)

Changes since v2.21.0:

- docs: document --version-bump on the release command (matt-edmondson)
- fix: honor --version-bump in the release command [patch] (matt-edmondson)

## v2.21.0 (minor)

Changes since v2.20.0:

- Print each log line once instead of again through a console logging provider [patch] (Claude)
- Pass the test context's cancellation token in the author email test (Claude)
- Link changelog authors by GitHub login, not display name [minor] (Claude)

## v2.20.0 (minor)

Changes since v2.19.0:

- [minor] Keep a repository's own license instead of overwriting it with MIT (Claude)
- Merge remote-tracking branch 'origin/main' into fix/215-absolute-workspace (Claude)
- Report the marketing version substitution from the library so it is covered by tests (Claude)
- Pass the test context's cancellation token in the test-argument capture helpers (Claude)
- Pass the test context's cancellation token in the iOS short version test (Claude)
- Pass the test context's cancellation token in the build retry test (Claude)
- Stamp the numeric core of the computed version as the iOS marketing version [patch] (Claude)
- Make the failed-build retry actually verbose instead of repeating the quiet rebuild [patch] (Claude)
- Fail the release when a project fails to pack instead of only warning [patch] (Claude)
- Compare relative-workspace test paths as the process directory reports them (Claude)
- Make a relative --workspace absolute so paths are not resolved twice [patch] (Claude)
- Reject an unknown --version-bump instead of publishing the detected version [patch] (Claude)
- Fail profile readme instead of writing it without a table when the org listing fails [patch] (Claude)
- Keep an existing COPYRIGHT.md instead of rewriting it from the clock [patch] (matt-edmondson)
- Pass the test's cancellation token when writing a project file in the release tests (Claude)
- Pass the test's cancellation token in the new release tests (Claude)
- Resolve release changelog paths against the workspace [patch] (Claude)
- Write an already-released version's changelog entry once (matt-edmondson)

## v2.19.4 (patch)

Changes since v2.19.3:

- Merge remote-tracking branch 'origin/main' into fix/215-absolute-workspace (Claude)
- Compare relative-workspace test paths as the process directory reports them (Claude)
- Make a relative --workspace absolute so paths are not resolved twice [patch] (Claude)

## v2.19.3 (patch)

Changes since v2.19.2:

- Report the marketing version substitution from the library so it is covered by tests (Claude)
- Pass the test context's cancellation token in the test-argument capture helpers (Claude)
- Pass the test context's cancellation token in the iOS short version test (Claude)
- Pass the test context's cancellation token in the build retry test (Claude)
- Stamp the numeric core of the computed version as the iOS marketing version [patch] (Claude)
- Make the failed-build retry actually verbose instead of repeating the quiet rebuild [patch] (Claude)
- Fail the release when a project fails to pack instead of only warning [patch] (Claude)
- Reject an unknown --version-bump instead of publishing the detected version [patch] (Claude)

## v2.19.2 (patch)

Changes since v2.19.1:

- Fail profile readme instead of writing it without a table when the org listing fails [patch] (Claude)

## v2.19.1 (patch)

Changes since v2.19.0:

- Keep an existing COPYRIGHT.md instead of rewriting it from the clock [patch] (matt-edmondson)
- Pass the test's cancellation token when writing a project file in the release tests (Claude)
- Pass the test's cancellation token in the new release tests (Claude)
- Resolve release changelog paths against the workspace [patch] (Claude)
- Write an already-released version's changelog entry once (matt-edmondson)

## v2.19.0 (minor)

Changes since v2.18.0:

- Show the last completed ci.yml run in the profile Status column (Claude)
- Release a prerelease of X.Y.0 as X.Y.0 on a Minor or Major bump (Claude)
- Match template links to repositories ignoring case, as GitHub does (Claude)
- Keep TAGS.md topics within GitHub's rules so one bad tag cannot block the update (Claude)
- Read every page of releases so a run of prereleases cannot hide the stable one (Claude)
- Accept OperationCanceledException from a cancelled ProcessRunner run (Claude)
- Accept OperationCanceledException from a cancelled ProcessRunner run (Claude)
- Move CI onto the shared ci-shared.yml pipeline (Claude)
- Fall back to an empty commit list in the changelog test's range lookup (Claude)
- Diff a -pre.1 changelog entry against the previous tag, not the stable release after it [patch] (Claude)
- Match bot patterns against the author, so human commits mentioning GitHub still count [patch] (Claude)
- Strip only a trailing .git from the remote URL, so ktsu-dev/.github no longer parses as ktsu-dev/hub [patch] (matt-edmondson)

## v2.18.5-pre.1 (prerelease)

Changes since v2.18.4:

- Bump the ktsu group with 3 updates (dependabot[bot])

## v2.18.4 (patch)

Changes since v2.18.3:

- Accept OperationCanceledException from a cancelled ProcessRunner run (Claude)
- Accept OperationCanceledException from a cancelled ProcessRunner run (Claude)

## v2.18.4-pre.1 (prerelease)

Changes since v2.18.3:

- Bump Polyfill from 11.4.1 to 11.4.2 (dependabot[bot])

## v2.18.3 (patch)

Changes since v2.18.2:

- Move CI onto the shared ci-shared.yml pipeline (Claude)

## v2.18.2 (patch)

Changes since v2.18.1:

- Fall back to an empty commit list in the changelog test's range lookup (Claude)
- Diff a -pre.1 changelog entry against the previous tag, not the stable release after it [patch] (Claude)
- Match bot patterns against the author, so human commits mentioning GitHub still count [patch] (Claude)

## v2.18.1 (patch)

Changes since v2.18.0:

- Strip only a trailing .git from the remote URL, so ktsu-dev/.github no longer parses as ktsu-dev/hub [patch] (matt-edmondson)

## v2.18.0 (minor)

Changes since v2.17.0:

- Test that ci passes --version-bump to the metadata stage (matt-edmondson)
- Apply a forced --version-bump to the version ci publishes (matt-edmondson)
- Sort -alpha, -beta and -rc tags below their release (matt-edmondson)
- Keep changelog subjects and authors intact when a commit subject contains '|' (Claude)

## v2.17.4 (patch)

Changes since v2.17.3:

- Keep changelog subjects and authors intact when a commit subject contains '|' (Claude)

## v2.17.3 (patch)

Changes since v2.17.2:

- Bump the ktsu group with 12 updates (dependabot[bot])

## v2.17.2 (patch)

Changes since v2.17.1:

- Bump the ktsu group with 10 updates (dependabot[bot])

## v2.17.1 (patch)

Changes since v2.17.0:

- Bump the ktsu group with 12 updates (dependabot[bot])

## v2.17.0 (minor)

Changes since v2.16.0:

- Address the two SonarCloud findings on this PR's own new code (matt-edmondson)
- Fix two ProcessRunnerTests that only failed off Linux (matt-edmondson)
- [minor] Delegate process execution to ktsu.RunCommand (matt-edmondson)
- fix: warn when a gh api call fails instead of reading it as no data [patch] (Claude)
- fix: count every page of commits in the activity window [patch] (Claude)
- Require the token at the call site, not an overload away (matt-edmondson)
- Run the new handler tests under the test's own token (matt-edmondson)
- Test the tool's command handlers directly [patch] (matt-edmondson)

## v2.16.4 (patch)

Changes since v2.16.3:

- Bump Polyfill from 11.3.0 to 11.4.0 (dependabot[bot])

## v2.16.3 (patch)

Changes since v2.16.2:

- Bump the ktsu group with 9 updates (dependabot[bot])

## v2.16.2 (patch)

Changes since v2.16.1:

- fix: warn when a gh api call fails instead of reading it as no data [patch] (Claude)

## v2.16.1 (patch)

Changes since v2.16.0:

- fix: count every page of commits in the activity window [patch] (Claude)
- Require the token at the call site, not an overload away (matt-edmondson)
- Run the new handler tests under the test's own token (matt-edmondson)
- Test the tool's command handlers directly [patch] (matt-edmondson)

## v2.16.0 (minor)

Changes since v2.15.0:

- Read build status from the shared CI caller (matt-edmondson)
- Gate Dependabot auto-merge on CI actually being green (Claude)
- fix: choose the repo's main project for Winget metadata, not an arbitrary csproj [patch] (Claude)

## v2.15.2 (patch)

Changes since v2.15.1:

- Gate Dependabot auto-merge on CI actually being green (Claude)

## v2.15.1 (patch)

Changes since v2.15.0:

- fix: choose the repo's main project for Winget metadata, not an arbitrary csproj [patch] (Claude)

## v2.15.0 (minor)

Changes since v2.14.0:

- fix: stop publishing RID zips for demo, sample and test projects [minor] (Claude)
- fix: report a bare platform SDK as shipping an app, not a library [patch] (matt-edmondson)
- Recognize every executable ktsu.Sdk suffix, not just .App and .Ios [patch] (Claude)
- ci: hold the blocking quality gate at the release, not at every pull request [patch] (Claude)
- ci: adopt the consolidated .NET workflow [patch] (Claude)

## v2.14.3 (patch)

Changes since v2.14.2:

- fix: report a bare platform SDK as shipping an app, not a library [patch] (matt-edmondson)

## v2.14.2 (patch)

Changes since v2.14.1:

- Recognize every executable ktsu.Sdk suffix, not just .App and .Ios [patch] (Claude)

## v2.14.1 (patch)

Changes since v2.14.0:

- ci: hold the blocking quality gate at the release, not at every pull request [patch] (Claude)
- ci: adopt the consolidated .NET workflow [patch] (Claude)

## v2.14.0 (minor)

Changes since v2.13.0:

- Fix `test all` running platform-incompatible projects it just logged as skipped (Claude)

## v2.13.0 (minor)

Changes since v2.12.0:

- Recognize the multi-\<Sdk Name\> project form as executable/test (Claude)

## v2.12.3 (patch)

Changes since v2.12.2:

- Bump System.CommandLine from 2.0.11 to 2.0.12 (dependabot[bot])

## v2.12.2 (patch)

Changes since v2.12.1:

- Bump the microsoft group with 6 updates (dependabot[bot])

## v2.12.1 (patch)

Changes since v2.12.0:

- Bump MSTest.Sdk from 4.3.3 to 4.4.0 (dependabot[bot])

## v2.12.0 (minor)

Changes since v2.11.0:

- feat: fail when the profile template promotes a retired repository [minor] (matt-edmondson)

## v2.11.0 (minor)

Changes since v2.10.0:

- feat: trade the prerelease, winget, and README columns for stars [minor] (matt-edmondson)

## v2.10.0 (minor)

Changes since v2.9.0:

- fix: clear the remaining analyzer findings on the profile code [patch] (matt-edmondson)
- fix: address the review findings on the profile generator [patch] (matt-edmondson)
- feat: report what each repository ships and which SDK it pins [minor] (matt-edmondson)
- feat: generate the organization profile README [minor] (matt-edmondson)

## v2.9.0 (minor)

Changes since v2.8.0:

- fix: merge every test project's coverage instead of picking one [minor] (matt-edmondson)
- fix: write the git identity locally instead of machine-wide [minor] (matt-edmondson)
- ci: make the SonarQube quality gate opt in [patch] (matt-edmondson)
- ci: adopt the unified dotnet workflow [patch] (matt-edmondson)
- fix: report an --exclude that matched nothing at information level [patch] (matt-edmondson)

## v2.8.2 (patch)

Changes since v2.8.1:

- ci: make the SonarQube quality gate opt in [patch] (matt-edmondson)
- ci: adopt the unified dotnet workflow [patch] (matt-edmondson)

## v2.8.1 (patch)

Changes since v2.8.0:

- fix: report an --exclude that matched nothing at information level [patch] (matt-edmondson)

## v2.8.0 (minor)

Changes since v2.7.0:

- feat: add --exclude to test all [minor] (matt-edmondson)

## v2.7.0 (minor)

Changes since v2.6.0:

- fix: run test all in one invocation and ask the Sdk for the host runtime [minor] (matt-edmondson)

## v2.6.0 (minor)

Changes since v2.5.0:

- docs: document test all, and name platforms as readers expect [patch] (matt-edmondson)
- feat: add test all, which tests against the host runtime only [minor] (matt-edmondson)
- feat: allow a test run to pin the host runtime [minor] (matt-edmondson)
- docs: plan the host runtime test command (matt-edmondson)
- fix: select the test project with --project instead of a positional path [patch] (matt-edmondson)

## v2.5.1 (patch)

Changes since v2.5.0:

- fix: select the test project with --project instead of a positional path [patch] (matt-edmondson)

## v2.5.0 (minor)

Changes since v2.4.0:

- docs: document --no-build and the release target [patch] (matt-edmondson)
- fix: release the commit that carries the version [patch] (matt-edmondson)
- feat: add --no-build to test run [minor] (matt-edmondson)
- docs: plan the no-build option and the release target fix (matt-edmondson)

## v2.4.0 (minor)

Changes since v2.3.0:

- refactor: split preparation from version resolution to preserve ci ordering [patch] (matt-edmondson)
- refactor: extract the CI pipeline stages into a service [minor] (matt-edmondson)
- docs: plan the pipeline extraction (matt-edmondson)

## v2.3.0 (minor)

Changes since v2.2.0:

- docs: document the ci skip flags [patch] (matt-edmondson)
- feat: add --no-test and --no-release to the ci command [minor] (matt-edmondson)
- refactor: extract the CI release decision behind a tested seam [patch] (matt-edmondson)
- docs: plan the ci skip flags (matt-edmondson)

## v2.2.0 (minor)

Changes since v2.1.0:

- docs: document the test commands and --no-test [patch] (matt-edmondson)
- feat: add --no-test to the build command [minor] (matt-edmondson)
- feat: add the test list and test run commands [minor] (matt-edmondson)
- fix: reject empty project path and strengthen TestProjectAsync test assertions [patch] (matt-edmondson)
- feat: run a single test project with coverage [minor] (matt-edmondson)
- fix: strengthen host-filtering regression test and use StringAssert [patch] (matt-edmondson)
- feat: list test projects with their platform [minor] (matt-edmondson)
- docs: plan the scoped test commands (matt-edmondson)
- fix: stop forks rewriting the copyright holder [patch] (matt-edmondson)
- docs: scope build badge to the default branch (matt-edmondson)
- docs: correct README, DESCRIPTION and TAGS metadata (matt-edmondson)
- [patch] Run build and test when the version increment is Skip (matt-edmondson)
- Fix nullability handling in GitHubActionsOutput.Write method (matt-edmondson)

## v2.1.6 (patch)

Changes since v2.1.5:

- fix: stop forks rewriting the copyright holder [patch] (matt-edmondson)

## v2.1.5 (patch)

Changes since v2.1.4:

- Bump the ktsu group with 9 updates (dependabot[bot])

## v2.1.4 (patch)

Changes since v2.1.3:

- docs: scope build badge to the default branch (matt-edmondson)
- docs: correct README, DESCRIPTION and TAGS metadata (matt-edmondson)

## v2.1.3 (patch)

Changes since v2.1.2:

- [patch] Run build and test when the version increment is Skip (matt-edmondson)

## v2.1.2 (patch)

Changes since v2.1.1:

- Bump the ktsu group with 9 updates (dependabot[bot])

## v2.1.1 (patch)

Changes since v2.1.0:

- Fix nullability handling in GitHubActionsOutput.Write method (matt-edmondson)

## v2.1.1-pre.1 (prerelease)

Changes since v2.1.0:

- Fix nullability handling in GitHubActionsOutput.Write method (matt-edmondson)

## v2.1.0 (minor)

Changes since v2.0.0:

- Update copyright notices and enhance GitHub Actions output handling (matt-edmondson)
- Sync .runsettings (KtsuTools)
- Sync .editorconfig (KtsuTools)
- Sync .gitattributes (KtsuTools)
- Sync global.json (KtsuTools)
- Sync .github\workflows\dotnet.yml (KtsuTools)
- Sync global.json (KtsuTools)
- [patch] Run CI from the installed KtsuBuild tool instead of a source clone (matt-edmondson)

## v2.0.2 (patch)

Changes since v2.0.1:

- Bump Polyfill from 11.0.1 to 11.0.2 (dependabot[bot])

## v2.0.1 (patch)

Changes since v2.0.0:

- [patch] Run CI from the installed KtsuBuild tool instead of a source clone (matt-edmondson)

## v2.0.0 (major)

Changes since v1.9.0:

- [major] Distribute the CLI as a dotnet tool (matt-edmondson)

## v1.9.0 (minor)

Changes since v1.8.0:

- [minor] Fix all CI build and SonarCloud warnings (matt-edmondson)
- [patch] Stop the changelog emitting an empty section for a release with no changes (matt-edmondson)
- [patch] fix(pack): pass solution context (SolutionDir/SolutionName) to per-project pack (matt-edmondson)
- chore: remove unused SourceLink package versions (matt-edmondson)
- chore: remove redundant package references (matt-edmondson)
- Remove stale files (matt-edmondson)
- Retry code-coverage collector pipe flake in test runner [patch] (Claude)

## v1.8.17 (patch)

Changes since v1.8.16:

- Merge remote-tracking branch 'refs/remotes/origin/main' (ktsu[bot])
- Sync .github\workflows\dotnet.yml (ktsu[bot])
- Sync .github\workflows\dependabot-merge.yml (ktsu[bot])
- Sync .gitattributes (ktsu[bot])

## v1.8.16 (patch)

Changes since v1.8.15:

- [patch] Stop the changelog emitting an empty section for a release with no changes (matt-edmondson)

## v1.8.15 (patch)

Changes since v1.8.14:

- Bump MSTest.Sdk from 4.3.2 to 4.3.3 (dependabot[bot])

## v1.8.14 (patch)

Changes since v1.8.13:

- Bump the ktsu group with 8 updates (dependabot[bot])

## v1.8.13 (patch)

Changes since v1.8.12:

- Bump System.CommandLine from 2.0.9 to 2.0.10 (dependabot[bot])
- Bump Polyfill from 10.11.2 to 11.0.1 (dependabot[bot])
- Bump the microsoft group with 6 updates (dependabot[bot])

## v1.8.12 (patch)

Changes since v1.8.11:

- Bump MSTest.Sdk from 4.3.0 to 4.3.2 (dependabot[bot])

## v1.8.11 (patch)

Changes since v1.8.10:

- Bump NSubstitute from 5.3.0 to 6.0.0 (dependabot[bot])

## v1.8.10 (patch)

Changes since v1.8.9:

- Bump MSTest.Sdk from 4.2.3 to 4.3.0 (dependabot[bot])

## v1.8.9 (patch)

Changes since v1.8.8:

- Bump the ktsu group with 8 updates (dependabot[bot])

## v1.8.8 (patch)

Changes since v1.8.7:

- Bump Polyfill from 10.11.0 to 10.11.2 (dependabot[bot])
- Bump the ktsu group with 8 updates (dependabot[bot])

## v1.8.7 (patch)

Changes since v1.8.6:

- [patch] fix(pack): pass solution context (SolutionDir/SolutionName) to per-project pack (matt-edmondson)

## v1.8.6 (patch)

Changes since v1.8.5:

- Merge remote-tracking branch 'refs/remotes/origin/main' (ktsu[bot])
- Sync .github\workflows\dotnet.yml (ktsu[bot])
- Sync global.json (ktsu[bot])

## v1.8.5 (patch)

Changes since v1.8.4:

- chore: remove unused SourceLink package versions (matt-edmondson)
- chore: remove redundant package references (matt-edmondson)
- Remove stale files (matt-edmondson)

## v1.8.4 (patch)

Changes since v1.8.3:

- Sync .github\workflows\dotnet.yml (ktsu[bot])
- Sync .github\dependabot.yml (ktsu[bot])
- Sync .serena\.gitignore (ktsu[bot])
- Sync .gitignore (ktsu[bot])
- Sync global.json (ktsu[bot])

## v1.8.3 (patch)

Changes since v1.8.2:

- Bump System.CommandLine from 2.0.8 to 2.0.9 (dependabot[bot])

## v1.8.2 (patch)

Changes since v1.8.1:

- Bump the microsoft group with 5 updates (dependabot[bot])

## v1.8.1 (patch)

Changes since v1.8.0:

- Retry code-coverage collector pipe flake in test runner [patch] (Claude)

## v1.8.0 (minor)

Changes since v1.7.0:

- Fix CA1506 coupling and resolve cross-platform IDE0055 line-ending errors (Claude)
- Auto-detect and validate iOS heads in the ci pipeline (Claude)
- Add TestFlight upload command (iOS support phase 4) (Claude)

## v1.7.0 (minor)

Changes since v1.6.0:

- Fix iOS packaging code-style errors flagged by CI (Claude)
- Add signed iOS packaging command (iOS support phase 3) (Claude)

## v1.6.0 (minor)

Changes since v1.5.0:

- Extract iOS build orchestration into testable IosBuildService (Claude)
- Remove unnecessary null-forgiving operator in FindAppBundles (Claude)
- Add unsigned iOS build command (iOS support phase 2) (Claude)

## v1.5.0 (minor)

Changes since v1.4.0:

- Add iOS-aware project classification and host build gating (Claude)
- Add plan for iOS build and publish support (Claude)

## v1.4.2 (patch)

Changes since v1.4.1:

- Bump Polyfill from 10.7.1 to 10.8.0 (dependabot[bot])

## v1.4.1 (patch)

Changes since v1.4.0:

- Bump Polyfill from 10.7.0 to 10.7.1 (dependabot[bot])

## v1.4.0 (minor)

Changes since v1.3.0:

- Fix metadata commit failing when files are identical (Claude)
- Add TAGS.md with NuGet package tags (matt-edmondson)
- [patch] Fix CI bootstrap deadlock: use current checkout for self-builds (matt-edmondson)
- [patch] Remove unnecessary null-forgiving operators after IsNullOrEmpty checks (IDE0370) (matt-edmondson)

## v1.3.24 (patch)

Changes since v1.3.23:

- Bump YamlDotNet from 17.1.0 to 18.0.0 (dependabot[bot])
- Bump Polyfill from 10.6.0 to 10.7.0 (dependabot[bot])

## v1.3.23 (patch)

Changes since v1.3.22:

- Bump Polyfill from 10.5.1 to 10.6.0 (dependabot[bot])

## v1.3.22 (patch)

Changes since v1.3.21:

- Bump MSTest.Sdk from 4.2.2 to 4.2.3 (dependabot[bot])

## v1.3.21 (patch)

Changes since v1.3.20:

- Bump System.CommandLine from 2.0.7 to 2.0.8 (dependabot[bot])

## v1.3.20 (patch)

Changes since v1.3.19:

- Bump the microsoft group with 7 updates (dependabot[bot])

## v1.3.19 (patch)

Changes since v1.3.18:

- Bump Polyfill from 10.5.0 to 10.5.1 (dependabot[bot])

## v1.3.18 (patch)

Changes since v1.3.17:

- Add TAGS.md with NuGet package tags (matt-edmondson)

## v1.3.17 (patch)

Changes since v1.3.16:

- Bump Polyfill from 10.4.0 to 10.5.0 (dependabot[bot])

## v1.3.16 (patch)

Changes since v1.3.15:

- Bump Polyfill from 10.3.0 to 10.4.0 (dependabot[bot])

## v1.3.15 (patch)

Changes since v1.3.14:

- Bump MSTest.Sdk from 4.2.1 to 4.2.2 (dependabot[bot])

## v1.3.14 (patch)

Changes since v1.3.13:

- Bump YamlDotNet from 17.0.1 to 17.1.0 (dependabot[bot])

## v1.3.13 (patch)

Changes since v1.3.12:

- Bump the system group with 1 update (dependabot[bot])

## v1.3.12 (patch)

Changes since v1.3.11:

- Bump the microsoft group with 7 updates (dependabot[bot])

## v1.3.11 (patch)

Changes since v1.3.10:

- Bump the system group with 1 update (dependabot[bot])

## v1.3.10 (patch)

Changes since v1.3.9:

- Bump the microsoft group with 7 updates (dependabot[bot])

## v1.3.9 (patch)

Changes since v1.3.8:

- Bump YamlDotNet from 17.0.0 to 17.0.1 (dependabot[bot])
- Bump Polyfill from 10.1.1 to 10.3.0 (dependabot[bot])

## v1.3.8 (patch)

Changes since v1.3.7:

- Bump YamlDotNet from 16.3.0 to 17.0.0 (dependabot[bot])
- Bump Polyfill from 10.0.0 to 10.1.1 (dependabot[bot])

## v1.3.7 (patch)

Changes since v1.3.6:

- Bump MSTest.Sdk from 4.1.0 to 4.2.1 (dependabot[bot])

## v1.3.6 (patch)

Changes since v1.3.5:

- Bump Polyfill from 9.24.0 to 10.0.0 (dependabot[bot])

## v1.3.5 (patch)

Changes since v1.3.4:

- Bump Polyfill from 9.23.0 to 9.24.0 (dependabot[bot])

## v1.3.4 (patch)

Changes since v1.3.3:

- [patch] Fix CI bootstrap deadlock: use current checkout for self-builds (matt-edmondson)
- [patch] Remove unnecessary null-forgiving operators after IsNullOrEmpty checks (IDE0370) (matt-edmondson)

## v1.3.3 (patch)

Changes since v1.3.2:

- Bump Polyfill from 9.11.0 to 9.12.0 (dependabot[bot])

## v1.3.2 (patch)

Changes since v1.3.1:

- Bump Polyfill from 9.10.0 to 9.11.0 (dependabot[bot])

## v1.3.1 (patch)

Changes since v1.3.0:

- Bump Polyfill from 9.9.0 to 9.10.0 (dependabot[bot])

## v1.3.0 (minor)

Changes since v1.2.0:

- Implement repository topics management and add related tests (matt-edmondson)

## v1.2.0 (minor)

Changes since v1.1.0:

- Add unit tests for ReleaseService, LineEndingHelper, ManifestGenerator, and WingetService (matt-edmondson)
- Add conditional metadata commit logic in CiCommand for official builds (matt-edmondson)
- Refactor CiCommand to extract pipeline execution logic into a separate method for improved readability and maintainability (matt-edmondson)
- Refactor WingetService to streamline library project handling and improve logging (matt-edmondson)
- Refactor WriteAuthorsFileAsync to use StringBuilder for improved performance (matt-edmondson)
- Sync .github\workflows\dotnet.yml (KtsuTools)
- Refactor CI permissions for least-privilege access, add SonarLint configuration, and streamline version bump parsing (matt-edmondson)
- Refactor CI command to use arguments array for backward compatibility (matt-edmondson)
- Refactor CI command to improve backward compatibility for version bump handling (matt-edmondson)
- Add version bump control to CI command and workflows (matt-edmondson)
- Dont fail when theres no executables to put in a winget manifest (matt-edmondson)
- refactor: remove skipped_release logic from workflow conditions (matt-edmondson)
- Remove update-winget-manifests.ps1 script as it is no longer needed for managing winget manifests. (matt-edmondson)

## v1.1.8 (patch)

Changes since v1.1.7:

- Add conditional metadata commit logic in CiCommand for official builds (matt-edmondson)

## v1.1.7 (patch)

Changes since v1.1.6:

- Refactor CiCommand to extract pipeline execution logic into a separate method for improved readability and maintainability (matt-edmondson)
- Refactor WingetService to streamline library project handling and improve logging (matt-edmondson)
- Refactor WriteAuthorsFileAsync to use StringBuilder for improved performance (matt-edmondson)
- Sync .github\workflows\dotnet.yml (KtsuTools)

## v1.1.7-pre.1 (prerelease)

Changes since v1.1.6:

- Sync .github\workflows\dotnet.yml (KtsuTools)

## v1.1.6 (patch)

Changes since v1.1.5:

- Merge remote-tracking branch 'refs/remotes/origin/main' (ktsu[bot])
- Sync .github\workflows\dotnet.yml (ktsu[bot])

## v1.1.5 (patch)

Changes since v1.1.4:

- Refactor CI permissions for least-privilege access, add SonarLint configuration, and streamline version bump parsing (matt-edmondson)

## v1.1.4 (patch)

Changes since v1.1.3:

- Refactor CI command to use arguments array for backward compatibility (matt-edmondson)
- Refactor CI command to improve backward compatibility for version bump handling (matt-edmondson)
- Add version bump control to CI command and workflows (matt-edmondson)
- Dont fail when theres no executables to put in a winget manifest (matt-edmondson)

## v1.1.3 (patch)

Changes since v1.1.2:

- Merge remote-tracking branch 'refs/remotes/origin/main' (ktsu[bot])
- Sync global.json (ktsu[bot])

## v1.1.2 (patch)

Changes since v1.1.1:

- refactor: remove skipped_release logic from workflow conditions (matt-edmondson)

## v1.1.1 (patch)

Changes since v1.1.0:

- Remove update-winget-manifests.ps1 script as it is no longer needed for managing winget manifests. (matt-edmondson)

## v1.1.0 (major)

- feat: add AUTHORS file handling to MetadataService for conditional inclusion (matt-edmondson)
- fix: add suppression for conditional log level evaluation performance warning in BuildLogger (matt-edmondson)
- fix: ensure latest tag retrieval does not fail by adding fallback to true (matt-edmondson)
- fix: update tag cloning logic to ensure correct latest version retrieval (matt-edmondson)
- feat: enhance CI pipeline by cloning latest KtsuBuild tag and simplifying build steps (matt-edmondson)
- feat: update project files to target .NET 10.0 and improve test visibility - Updated KtsuBuild.CLI.csproj and KtsuBuild.csproj to target net10.0 - Added InternalsVisibleTo attribute for KtsuBuild.Tests - Modified KtsuBuild.Tests.csproj to target net10.0 and include additional package references - Refactored test files to use ConfigureAwait(false) for async calls (matt-edmondson)
- refactor: remove embedded resource template and use constant for license template (matt-edmondson)
- docs: add CLAUDE.md for project guidance and update README.md for clarity and usage instructions (matt-edmondson)
- fix: update no-commit option description for clarity (matt-edmondson)
- refactor: remove unnecessary test package references and improve project detection logic (matt-edmondson)
- Additional initial work (matt-edmondson)
- refactor: simplify variable declarations and enhance code readability across command files (matt-edmondson)
- feat: update default single file option and enhance build logging (matt-edmondson)
- Refactor and enhance KtsuBuild utilities and services (matt-edmondson)
- Add unit tests for Changelog and License generation (matt-edmondson)
- Add Winget manifest generation functionality (matt-edmondson)
- Initial files (matt-edmondson)

