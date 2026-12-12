namespace AppAnimaux.Mobile;

public partial class AppShell : Shell
{
	public AppShell(IServiceProvider services)
	{
		InitializeComponent();
		Items.Add(CreateTab("Accueil", services.GetRequiredService<HomePage>()));
		Items.Add(CreateTab("Entraide", services.GetRequiredService<MainPage>()));
		Items.Add(CreateTab("Messages", services.GetRequiredService<MessagesPage>()));
		Items.Add(CreateTab("Annuaire", services.GetRequiredService<DirectoryPage>()));
		Items.Add(CreateTab("Espace pro", services.GetRequiredService<ProfessionalPage>()));
		Items.Add(CreateTab("Profil", services.GetRequiredService<ProfilePage>()));
		Items.Add(CreateTab("Forum", services.GetRequiredService<ForumPage>()));
		Items.Add(CreateTab("Assistant", services.GetRequiredService<AssistantPage>()));
	}

	private static Tab CreateTab(string title, Page page)
	{
		var tab = new Tab { Title = title, Route = title.Replace(" ", "") };
		tab.Items.Add(new ShellContent { Title = title, Content = page });
		return tab;
	}
}
