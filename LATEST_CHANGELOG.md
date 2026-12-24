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

