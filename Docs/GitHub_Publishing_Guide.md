# Publish DatacenterXR to the team GitHub organization

Use the prepared local Git working copy for the first upload. It contains the Unity source folders, package manifests and lockfile, Unity metadata, and shared documentation. The original project remains your configured workstation copy. The publish copy has a blank Core API origin in `MRLab`, uses **Visible Meta Files** with **Force Text** serialization, and clears a TextMesh Pro default sprite reference whose asset was already missing. [Unity version control settings](https://docs.unity.com/en-us/engine/6000.0/manual/get-started/project-configuration/version-control/versioncontrolintegration)

```powershell
Set-Location -LiteralPath 'D:\Fall 2026\DatacenterXR\.codex_tmp\github-publish\DatacenterXR'
git status --short
git branch --show-current
```

Expect the `main` branch and untracked files before your first commit. This working copy is a snapshot. Add any later changes you want in the first push before committing, and keep private scene values out of shared commits.

## 1. Review what will be shared

Review the [rack asset inventory](RackAssetInventory.md) with your team. The rack frame, eight server exports, switch model and textures, and unused rear PDU still need documented provenance or redistribution permission. Check the separately bundled Meta OpenXR operator layer under `Assets/XR/APILayers~` as well. Record the source and terms for each item. For anything your team cannot share, replace it with a cleared asset in Unity and check the scene references before publishing. Repository visibility controls access to the copy your team uploads.

Review `Assets`, `Packages`, and `ProjectSettings` as a set. In particular, keep the scene, prefab, material, asset, and folder `.meta` files. `.gitignore` excludes Unity caches, recovery scenes, local test kits, screenshots and logs under the scratch directory, APKs, signing files, and the private deployment handoff. `ModelSources` and root design drafts stay with the original workstation copy. [Unity asset workflow](https://docs.unity3d.com/Manual/AssetWorkflow.html)

Add the reviewed files and inspect the staged set before committing.

```powershell
git add -- .gitignore .gitattributes README.md Assets Packages ProjectSettings Docs Demo baseline.yaml
git diff --cached --stat
git diff --cached --name-only
git ls-files -- Library Temp Logs UserSettings Builds .codex_tmp ModelSources
```

The final command should produce no output. Review the staged scene settings and source for real credentials, signing material, or internal deployment values before continuing. Keep secrets outside Git and use your team's approved sharing channel for test access. [GitHub guidance on importing local code](https://docs.github.com/en/migrations/importing-source-code/using-the-command-line-to-import-source-code/adding-locally-hosted-code-to-github)

## 2. Make the first local commit

Check the Git identity attached to the commit and set it for this repository if needed. Use the email associated with your GitHub account or its GitHub-provided private email.

```powershell
git config --get user.name
git config --get user.email
# Run the next two lines only if the current values need changing.
# git config user.name 'Your Name'
# git config user.email 'YOUR_GITHUB_EMAIL'

git commit -m 'Initial DatacenterXR Unity project'
git log -1 --oneline
git status --short
```

## 3. Create an empty private repository in the organization

1. Sign in to GitHub and choose **New repository**.
2. Select your team organization as **Owner**, for example **AR-IMMS**, and choose a name such as `datacenter-xr`.
3. Select **Private** for the initial team rollout. Leave the GitHub README, `.gitignore`, and license initialization options off so the remote starts empty.
4. Create the repository and copy its HTTPS URL. If the organization is unavailable in the owner picker, ask an organization owner to create the empty repository and grant your team write access. [Create a repository](https://docs.github.com/en/repositories/creating-and-managing-repositories/creating-a-new-repository) · [Manage team repository access](https://docs.github.com/en/organizations/managing-user-access-to-your-organizations-repositories/managing-repository-roles/managing-team-access-to-an-organization-repository)

## 4. Connect the remote and push

Replace the example URL with the HTTPS URL on the repository's Quick Setup page. Git for Windows can open a browser sign-in through Git Credential Manager. Complete your organization's SSO step if GitHub prompts for it. [GitHub credentials with Git](https://docs.github.com/en/get-started/git-basics/caching-your-github-credentials-in-git)

```powershell
git remote add origin 'https://github.com/AR-IMMS/datacenter-xr.git'
git remote -v
git push -u origin main
```

If `origin` already exists, check it with `git remote get-url origin`. Change it with `git remote set-url origin '<verified HTTPS URL>'` only after confirming the intended organization and repository. If the remote already has commits, clone it to a separate folder and bring in the approved Unity files on a branch so you preserve the existing history. [Managing Git remotes](https://docs.github.com/en/get-started/git-basics/managing-remote-repositories)

## 5. Verify a teammate can clone and open it

Use a separate folder for the clean-clone check.

```powershell
Set-Location -LiteralPath 'D:\Fall 2026'
git clone 'https://github.com/AR-IMMS/datacenter-xr.git' 'DatacenterXR-clean-check'
Set-Location -LiteralPath 'D:\Fall 2026\DatacenterXR-clean-check'
git status --short
```

Open the cloned folder in Unity Hub with `6000.6.0f1`. Wait for the package restore and asset import. Open `Assets/Scenes/MRLab.unity` and check the rack prefab, its materials, the eight node selections, the startup QR UI, and the Android or Meta Quest build profile. Apply approved test endpoint values locally when you run the live Flow 5 checks. Compare the clean clone's results with the source state before asking teammates to build on it.

Use the published checkout or a fresh clone for ongoing work. Create feature branches for Unity changes, carry the corresponding `.meta` files, and review scene and prefab changes through pull requests.

```powershell
git switch -c feat/quest-panel-update
# Make and verify the Unity changes, then stage and commit the reviewed files.
git push -u origin feat/quest-panel-update
```

## Large assets and APKs

The initial publish copy's source files fit in ordinary Git. GitHub warns for files larger than 50 MiB and blocks regular Git files larger than 100 MiB. If your team later needs large licensed art files, agree on Git LFS before their first commit. Keep build artifacts in your team's approved distribution channel, or attach an approved APK to a repository release separately from the source history. [GitHub file limits](https://docs.github.com/en/repositories/working-with-files/managing-large-files/about-large-files-on-github) · [Configure Git LFS](https://docs.github.com/en/repositories/working-with-files/managing-large-files/configuring-git-large-file-storage)
