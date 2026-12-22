<#
.SYNOPSIS
Lets the research workflow research-test-lab.yml run on Firebase Test Lab (issue #83). Run once, from Jamie's PC.

.DESCRIPTION
Run after the Firebase project exists (made in the Firebase console, left on the free Spark plan) and after
`gcloud auth login` as its owner. It turns on Test Lab's APIs, makes a service account that may run tests, and lets
GitHub act as that account by Workload Identity Federation, only from this repository's research/ branches, so no key
is ever made or stored. Then it sets the three repository variables the workflow reads. Running it again changes
nothing that is already in place.

.PARAMETER Project
The Firebase project's id, as the Firebase console shows it under Project settings.
#>
param([Parameter(Mandatory)][string] $Project)

$ErrorActionPreference = 'Stop'
$env:CLOUDSDK_CORE_DISABLE_PROMPTS = '1'
$gcloud = Join-Path $env:LOCALAPPDATA 'google-cloud-sdk\bin\gcloud.cmd'

# The repository and its owner by number, which stay the same if either is renamed.
$Repo = 'j2k2Ham/trovolve'
$RepoId = '1062883946'
$OwnerId = '232385571'
$Pool = 'github'
$Provider = 'trovolve'
$Account = 'test-lab-runner'
$Email = "$Account@$Project.iam.gserviceaccount.com"

function Invoke-Gcloud {
    & $gcloud @args
    if ($LASTEXITCODE) { throw "gcloud $($args -join ' ') failed with $LASTEXITCODE" }
}

function Test-Gcloud {
    & $gcloud @args *> $null
    $LASTEXITCODE -eq 0
}

Invoke-Gcloud config set project $Project
$number = Invoke-Gcloud projects describe $Project --format 'value(projectNumber)'

Invoke-Gcloud services enable testing.googleapis.com toolresults.googleapis.com iam.googleapis.com `
    iamcredentials.googleapis.com sts.googleapis.com

if (-not (Test-Gcloud iam service-accounts describe $Email)) {
    Invoke-Gcloud iam service-accounts create $Account --display-name 'GitHub research runs on Test Lab'
}
# Test Lab's own results bucket needs Editor of whoever starts a run; a bucket of Trovolve's own would need billing,
# which this project, kept on the free plan so that it can never be charged, does not have.
Invoke-Gcloud projects add-iam-policy-binding $Project --member "serviceAccount:$Email" --role roles/editor `
    --condition None --format none

if (-not (Test-Gcloud iam workload-identity-pools describe $Pool --location global)) {
    Invoke-Gcloud iam workload-identity-pools create $Pool --location global --display-name 'GitHub Actions'
}
if (-not (Test-Gcloud iam workload-identity-pools providers describe $Provider --location global `
        --workload-identity-pool $Pool)) {
    # A flags file, as the condition's quotes and && would not survive gcloud.cmd's own command line.
    $flags = New-TemporaryFile
    try {
        @"
--issuer-uri: https://token.actions.githubusercontent.com
--attribute-mapping: google.subject=assertion.sub,attribute.repository_id=assertion.repository_id,attribute.repository_owner_id=assertion.repository_owner_id,attribute.ref=assertion.ref
--attribute-condition: assertion.repository_id == '$RepoId' && assertion.repository_owner_id == '$OwnerId' && assertion.ref.startsWith('refs/heads/research/')
--display-name: Trovolve research branches
"@ | Set-Content -Path $flags -Encoding utf8
        Invoke-Gcloud iam workload-identity-pools providers create-oidc $Provider --location global `
            --workload-identity-pool $Pool --flags-file $flags
    }
    finally {
        Remove-Item $flags
    }
}
Invoke-Gcloud iam service-accounts add-iam-policy-binding $Email --role roles/iam.workloadIdentityUser `
    --member "principalSet://iam.googleapis.com/projects/$number/locations/global/workloadIdentityPools/$Pool/attribute.repository_id/$RepoId" `
    --format none

$providerName = "projects/$number/locations/global/workloadIdentityPools/$Pool/providers/$Provider"
gh variable set TEST_LAB_PROJECT --repo $Repo --body $Project
gh variable set TEST_LAB_PROVIDER --repo $Repo --body $providerName
gh variable set TEST_LAB_SERVICE_ACCOUNT --repo $Repo --body $Email
if ($LASTEXITCODE) { throw 'gh variable set failed' }

Write-Output "Test Lab is ready for $Repo's research branches: $Project ($number), $Email."
