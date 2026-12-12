# Reprise frontend MAUI — 11 décembre 2026

## État vérifié

| Écran | Route passerelle réelle | État |
|---|---|---|
| Accueil / notifications | `GET /notifications/mine`, `POST /notifications/read-all` | Branché, compilé Android, non exécuté sur appareil |
| Entraide | `/pets/*`, `/help-requests/*`, `/conversations/*` | Parcours existant conservé, tests backend ciblés passés |
| Messages | `GET/POST /conversations/{id}/messages` | Fil branché ; boîte de réception paginée absente du contrat mobile actuel |
| Annuaire | `GET /professionals/search` | Recherche ville/catégorie branchée ; aucune adresse exacte affichée |
| Profil | `GET/PUT /profiles/me` | Consultation/édition et déconnexion branchées |

La navigation Shell contient désormais Accueil, Entraide, Messages, Annuaire et Profil. Les opérations longues des nouvelles pages ont un état chargement/erreur et annulent la requête UI précédente. La déconnexion efface les jetons et le brouillon privé local.

## Tests de ce lot

- `dotnet build src/AppAnimaux.Mobile/AppAnimaux.Mobile.csproj -f net10.0-android --no-restore` : réussi, 0 avertissement, 0 erreur.
- `dotnet test tests/PrivateMessagingService.Tests/PrivateMessagingService.Tests.csproj --no-restore --filter "FullyQualifiedName~HelpOfferConversationTests"` : 4/4 réussis. Les assertions distinctes couvrent C en lecture/écriture et l'idempotence de la relance.
- `& .\tests\e2e\check-output-safety.ps1` : réussi. Le nom court `H` et les sorties explicites de jeton/mot de passe sont interdits.
- `dotnet test AppAnimaux.sln --no-restore` : 61 réussis, 7 échoués. Les sept sont les tests d'intégration `Shared.Messaging.Tests`; Docker est inaccessible sur `npipe://./pipe/docker_engine` avec `UnauthorizedAccessException`. Ils ne sont pas déclarés réussis dans ce passage.
- Android : aucun `adb`, SDK Android, émulateur ou téléphone connecté détecté. L'interface n'est donc pas validée sur Android.

La restauration déjà réalisée concernait uniquement `helprequest_db`, pas toutes les bases.

## Blocages et suite ordonnée

1. Installer le composant Android de Visual Studio ou rendre `adb` accessible, démarrer un AVD ou connecter un téléphone avec débogage USB, puis vérifier `adb devices -l` et lancer `dotnet build -t:Run -f net10.0-android src/AppAnimaux.Mobile/AppAnimaux.Mobile.csproj`.
2. Docker : démarrer Docker Desktop avec l'accès au pipe pour l'utilisateur courant, puis relancer `dotnet test tests/Shared.Messaging.Tests/Shared.Messaging.Tests.csproj --no-restore`.
3. Extraire le parcours Entraide encore monolithique de `MainPage.cs` en view model/client de fonctionnalité sans changer son comportement.
4. Ajouter édition/suppression d'animaux et médias après vérification des DTO Media/Pet, puis boîte de réception/non-lus/pagination selon le contrat conversations.
5. Brancher espace pro, avis/signalements, forum et chatbot, chacun après lecture de son contrôleur et de ses modèles. Ne pas brancher les routes pro `verified`/`subscription` au mobile tant que leur autorisation serveur n'est pas corrigée.
6. Récupération et suppression de compte : contrat Identity à confirmer/ajouter localement ; ne pas simuler.
7. Monétisation : les services existent mais ne doivent être exposés au mobile que via des routes passerelle utilisateur sûres et une sandbox déjà configurée. Aucun achat réel n'a été activé.

Administration, modération avancée, campagnes et reporting restent destinés à un futur tableau de bord web, pas à l'application mobile.

## Reprise du 12 décembre 2026 sur la base de aac7537

- Entraide utilise la liste simple de `GET /pets/mine` puis la fiche détaillée de l’animal sélectionné. La modification du nom et de l’espèce conserve les autres champs. L’ajout de photos privées passe par deux requêtes. En cas d’échec de la seconde, un fichier peut rester sans lien. Aucune route DELETE média ou photo n’est disponible.
- Messages charge les conversations par 20 et les messages par 50. La requête de boîte calcule les non-lus par membre. La lecture transmet le dernier message de la première page. Les requêtes SQL restent à valider sur PostgreSQL avec deux membres et un tiers.
- Annuaire donne accès aux avis publics et au signalement. L’espace pro charge et publie la fiche du compte connecté. Aucune modification du statut vérifié ou de l’abonnement. La rédaction d’un avis nécessite une mise en relation identifiable et autorisée.
- Forum ouvre les réponses depuis la liste. Assistant reste sur le contrat de question existant. Les actions des pages de fonctionnalité sont sérialisées par page. La déconnexion tente la révocation puis recrée les pages pour vider les données affichées.
- Récupération et suppression du compte sans contrat Identity disponible. Aucun parcours de paiement activé.

### Recette Android restante

Utiliser un AVD ou appareil de test, la passerelle locale et des comptes dédiés. Vérifier `adb devices -l`, puis exécuter `adb reverse tcp:5012 tcp:5012` et `dotnet build src/AppAnimaux.Mobile/AppAnimaux.Mobile.csproj -f net10.0-android -c Debug -t:Run`. Release conserve une adresse volontairement inactive.

1. Tester la connexion depuis Entraide et le retour à l’accueil, les notifications, le profil et les erreurs réseau. Vérifier les onglets supplémentaires sur petit écran.
2. Sélectionner le deuxième animal, modifier son nom, ajouter et ouvrir une photo privée. Vérifier l’association à la demande puis l’annulation et la confirmation de suppression sur un animal de test.
3. Vérifier les limites de pagination, l’indicateur de lecture entre deux comptes et le refus d’accès d’un tiers. Tester un envoi interrompu.
4. Essayer la fiche pro, les avis, le forum et l’assistant avec des données de test. Vérifier les listes vides et les erreurs. Tester la déconnexion hors ligne et le changement de compte sans réapparition de contenu privé.
