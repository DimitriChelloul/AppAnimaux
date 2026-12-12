# Configuration locale et secrets

Les fichiers `appsettings*.json` suivis décrivent uniquement la structure de configuration. Les valeurs sensibles sont injectées au lancement et ne doivent jamais être placées dans MAUI, un fichier suivi, un log ou un artefact.

Variables standard pour chaque service concerné :

- `ConnectionStrings__Default` : connexion PostgreSQL du service.
- `RabbitMq__Password` : mot de passe RabbitMQ.
- `Jwt__SigningKey` : clé partagée par IdentityService et ApiGatewayService.
- `OpenAi__ApiKey`, `Stripe__SecretKey`, `Stripe__WebhookSecret` : secrets serveur uniquement, pour les services qui les utilisent.

Pour Compose, définir localement `APPANIMAUX_POSTGRES_PASSWORD` et `APPANIMAUX_RABBITMQ_PASSWORD`. Le fichier compose refuse maintenant de démarrer si ces variables manquent.

Le script `scripts/New-LocalSecrets.ps1` crée `.env.local.txt`, ignoré par Git. Il génère les mots de passe locaux PostgreSQL/RabbitMQ, la clé JWT et le mot de passe E2E sans en afficher les valeurs. Les clés de fournisseurs externes ne sont volontairement ni inventées ni activées.

Exemple PowerShell avec valeurs fictives :

```powershell
$env:ConnectionStrings__Default = '<local-postgres-connection>'
$env:RabbitMq__Password = '<local-rabbitmq-password>'
$env:Jwt__SigningKey = '<local-signing-key-at-least-32-characters>'
```

Utiliser des valeurs propres à la base de test. Ne pas modifier les identifiants d'une base existante. Les environnements autres que le poste local doivent fournir leurs secrets via leur mécanisme d'injection ; aucun défaut de développement n'est accepté.
