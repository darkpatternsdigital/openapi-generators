# Testing NuGet packages built by GitHub Actions

1. Set up a GitHub personal access token.

    In GitHub, go to your Settings (under your profile icon), find the Developer Settings section, and open the Personal Access Tokens section. Click "Generate a new token" and configure it with the following settings. (The Note may be whatever you want to remember what it was for; I usually name it for the computer and purpose the key was for so it is easy to delete/revoke later.)

    <img src="./github-packages-key-settings.png" alt="GitHub Key Settings" width="600" />

    Save the generated key after saving - at least through step 2. (You may regenerate it if you lose it.)

2. Create a file called `NuGet.config` either at or above your project structure on your file system. (I would recommend putting it above your git directory so you do not check it in!) In it, put the following contents, replacing `--your-key--` with the key from step 1:

        <?xml version="1.0" encoding="utf-8"?>
        <configuration>
          <packageSources>
            <add key="github-ps" value="https://nuget.pkg.github.com/darkpatternsdigital/index.json" />
          </packageSources>
          <packageSourceCredentials>
            <github-ps>
                <add key="Username" value="mdekrey" />
                <add key="ClearTextPassword" value="--your-key--" />
              </github-ps>
          </packageSourceCredentials>
        </configuration>

3. Update your project file to reference the versions from GitHub. A build's packages have the version they'll be released with, plus a prerelease suffix with the SHA of the commit that was built: `<version>-sha.<commit>`. Every package from one build has the same suffix on its own version, such as `0.35.0-sha.<commit>` for `DarkPatterns.OpenApiCodegen.CSharp` and `0.22.0-sha.<commit>` for `DarkPatterns.OpenApiCodegen.Json.Extensions`.

    For a pull request, the commit is GitHub's merge commit for the pull request, not its head commit, and each push to the pull request builds a new one. To find the current merge commit, or to list the published versions, newest first:

        gh pr view <number> --repo darkpatternsdigital/openapi-generators --json potentialMergeCommit --jq .potentialMergeCommit.oid
        gh api orgs/darkpatternsdigital/packages/nuget/DarkPatterns.OpenApiCodegen.CSharp/versions --jq '.[].name'

    The pull request's build log also shows the version, in the step that publishes the packages.

        <PackageReference Include="DarkPatterns.OpenApiCodegen.CSharp" Version="--version-number--" PrivateAssets="All" />

4. Restore your project. If you've done everything correctly, it should build using the test version of the package!
