# Inventaire des secrets locaux

Ce document inventorie des **noms de configuration**, jamais leurs valeurs. Toute valeur serveur reste hors de Git, de MAUI, des journaux et des artefacts mobiles.

| Nom exact | Source locale | Services | Obligatoire hors développement | Rotation |
|---|---|---|---| --- |
| `ConnectionStrings__Default` | variable d'environnement du processus | chaque service avec PostgreSQL | oui | À renouveler si utilisé avant expurgation |
| `RabbitMq__Password` | variable d'environnement du processus | services producteurs/consommateurs | oui | À renouveler si utilisé avant expurgation |
| `Jwt__SigningKey` | variable d'environnement du processus | IdentityService, ApiGatewayService | oui, minimum 32 caractères | Non vérifiée |
| `OpenAi__ApiKey` | magasin local ou variable d'environnement | ChatbotService uniquement | si fournisseur activé | Non vérifiée |
| `Stripe__SecretKey` | magasin local ou variable d'environnement | PaymentService uniquement | si paiements activés | Non vérifiée |
| `Stripe__WebhookSecret` | magasin local ou variable d'environnement | PaymentService uniquement | si webhooks activés | Non vérifiée |
| `APPANIMAUX_POSTGRES_PASSWORD` | `.env.local.txt` ignoré ou session PowerShell | Docker Compose local | oui | À renouveler si utilisé avant expurgation |
| `APPANIMAUX_RABBITMQ_PASSWORD` | `.env.local.txt` ignoré ou session PowerShell | Docker Compose local | oui | À renouveler si utilisé avant expurgation |

## Démarrage local

1. Exécuter `./scripts/New-LocalSecrets.ps1`. Le script crée `.env.local.txt`, ignoré par Git, sans afficher les valeurs.
2. Charger les variables dans la session locale selon les instructions du script.
3. Vérifier la présence des variables sans imprimer leur contenu.
4. Démarrer l'infrastructure avec `docker compose up -d postgres rabbitmq`.
5. Lancer les services depuis la même session pour qu'ils héritent de la configuration.

Les clés OpenAI et Stripe ne sont ni générées ni requises tant que les fonctions correspondantes restent désactivées. Aucun de ces noms ne doit être ajouté comme secret au projet `AppAnimaux.Mobile`; le mobile ne conserve que les jetons de session utilisateur dans `SecureStorage`.

## Publication et rotation

Les fichiers `appsettings*.json` suivis doivent contenir uniquement des valeurs vides ou explicitement factices. Une valeur réelle retrouvée dans Git, une image publiée ou un journal impose une rotation urgente par le propriétaire du compte. Cette rotation et toute réécriture d'historique sont hors de cette procédure.

Avant toute publication, reconstruire et contrôler les images locales des services Identity, Gateway, Payment et Chatbot, puis vérifier leur configuration et leurs couches sans imprimer les variables. La validation de pull request ne publie aucune image.
