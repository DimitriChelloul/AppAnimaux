param([string]$BaseUrl = 'http://localhost:5012')

$ErrorActionPreference = 'Stop'
if ([string]::IsNullOrWhiteSpace($env:APPANIMAUX_E2E_PASSWORD)) {
    throw 'APPANIMAUX_E2E_PASSWORD must be injected.'
}

$suffix = [Guid]::NewGuid().ToString('N')
function Register-TestUser([string]$name) {
    Invoke-RestMethod -Method Post -Uri "$BaseUrl/auth/register" -ContentType 'application/json' -Body (@{
        email = "$name-$suffix@example.test"
        password = $env:APPANIMAUX_E2E_PASSWORD
    } | ConvertTo-Json)
}
function Get-AuthHeaders($auth) { @{ Authorization = "Bearer $($auth.accessToken)" } }

$a = Register-TestUser 'a'
$b = Register-TestUser 'b'
$c = Register-TestUser 'c'
$ha = Get-AuthHeaders $a
$hb = Get-AuthHeaders $b
$hc = Get-AuthHeaders $c

$pet = Invoke-RestMethod -Method Post -Uri "$BaseUrl/pets" -Headers $ha -ContentType 'application/json' -Body (@{
    name = 'Milo'; species = 'chien'; breed = $null; sex = $null; birthdate = $null; weightKg = $null
    color = $null; microchipId = $null; tattooId = $null; isNeutered = $false; allergies = $null; notes = $null
} | ConvertTo-Json)

$draft = Invoke-RestMethod -Method Post -Uri "$BaseUrl/help-requests" -Headers $ha -ContentType 'application/json' -Body (@{
    petId = $pet.pet.id; title = 'Promenade de test'; description = 'Parcours local'; helpType = 'promenade'
    city = 'Paris'; postalCode = '75000'; latitude = $null; longitude = $null; startAt = $null; endAt = $null
    isPaid = $false; budgetAmount = $null; currency = 'EUR'
} | ConvertTo-Json)
Invoke-WebRequest -UseBasicParsing -Method Post -Uri "$BaseUrl/help-requests/$($draft.helpRequest.id)/publish" -Headers $ha | Out-Null

$found = @(Invoke-RestMethod -Method Get -Uri "$BaseUrl/help-requests/search?page=1&pageSize=50" -Headers $hb)
if (-not ($found.id -contains $draft.helpRequest.id)) { throw 'Published request not found.' }

$offer = Invoke-RestMethod -Method Post -Uri "$BaseUrl/help-requests/$($draft.helpRequest.id)/proposals" -Headers $hb -ContentType 'application/json' -Body (@{
    message = 'Disponible avant acceptation'; proposedAmount = $null; currency = 'EUR'
} | ConvertTo-Json)

$thread = $null
for ($i = 0; $i -lt 30; $i++) {
    $candidate = Invoke-RestMethod -Method Get -Uri "$BaseUrl/conversations/help-offers/$($offer.id)" -Headers $ha
    if ($candidate.status -eq 'ready') { $thread = $candidate; break }
    Start-Sleep -Milliseconds 500
}
if ($null -eq $thread) { throw 'Conversation stayed preparing.' }
$conversationId = $thread.conversation.conversation.id

Invoke-RestMethod -Method Post -Uri "$BaseUrl/conversations/$conversationId/messages" -Headers $hb -ContentType 'application/json' -Body (@{
    content = 'Bonjour avant acceptation'; messageType = 'text'; attachments = $null
} | ConvertTo-Json) | Out-Null
$before = Invoke-RestMethod -Method Get -Uri "$BaseUrl/conversations/$conversationId/messages?page=1&pageSize=50" -Headers $ha
if ($before.count -lt 1) { throw 'Requester cannot read helper message.' }
Invoke-RestMethod -Method Post -Uri "$BaseUrl/conversations/$conversationId/messages" -Headers $ha -ContentType 'application/json' -Body (@{
    content = 'Réponse avant acceptation'; messageType = 'text'; attachments = $null
} | ConvertTo-Json) | Out-Null

$thirdLookup = Invoke-RestMethod -Method Get -Uri "$BaseUrl/conversations/help-offers/$($offer.id)" -Headers $hc
if ($thirdLookup.status -ne 'preparing') { throw 'Third party learned conversation details.' }
$thirdWriteStatus = 0
try {
    Invoke-WebRequest -UseBasicParsing -Method Post -Uri "$BaseUrl/conversations/$conversationId/messages" -Headers $hc -ContentType 'application/json' -Body (@{
        content = 'Intrusion'; messageType = 'text'; attachments = $null
    } | ConvertTo-Json) | Out-Null
    $thirdWriteStatus = 200
} catch { $thirdWriteStatus = [int]$_.Exception.Response.StatusCode }
if ($thirdWriteStatus -lt 400) { throw 'Third party could write.' }

Invoke-RestMethod -Method Post -Uri "$BaseUrl/help-requests/$($draft.helpRequest.id)/proposals/$($offer.id)/accept" -Headers $ha | Out-Null
Start-Sleep -Milliseconds 500
$afterThread = Invoke-RestMethod -Method Get -Uri "$BaseUrl/conversations/help-offers/$($offer.id)" -Headers $hb
if ($afterThread.conversation.conversation.id -ne $conversationId) { throw 'Conversation changed after acceptance.' }
$afterMessages = Invoke-RestMethod -Method Get -Uri "$BaseUrl/conversations/$conversationId/messages?page=1&pageSize=50" -Headers $hb
if ($afterMessages.count -lt 2) { throw 'Messages lost after acceptance.' }
Invoke-WebRequest -UseBasicParsing -Method Post -Uri "$BaseUrl/help-requests/$($draft.helpRequest.id)/complete" -Headers $ha | Out-Null

$invalidTokenStatus = 0
try {
    Invoke-WebRequest -UseBasicParsing -Uri "$BaseUrl/pets/mine" -Headers @{ Authorization = 'Bearer invalid' } | Out-Null
    $invalidTokenStatus = 200
} catch { $invalidTokenStatus = [int]$_.Exception.Response.StatusCode }

[PSCustomObject]@{
    Accounts = 3
    PetCreated = $true
    RequestPublished = $true
    ConversationReady = $true
    MessagesBeforeAcceptance = $before.count
    ThirdPartyWriteStatus = $thirdWriteStatus
    SameThreadAfterAcceptance = $true
    MessagesAfterAcceptance = $afterMessages.count
    Completed = $true
    InvalidTokenStatus = $invalidTokenStatus
}
