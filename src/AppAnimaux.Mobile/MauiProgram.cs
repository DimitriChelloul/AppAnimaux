using Microsoft.Extensions.Logging;

namespace AppAnimaux.Mobile;

public static class MauiProgram
{
	public static MauiApp CreateMauiApp()
	{
		var builder = MauiApp.CreateBuilder();
		builder
			.UseMauiApp<App>()
			.ConfigureFonts(fonts =>
			{
				fonts.AddFont("OpenSans-Regular.ttf", "OpenSansRegular");
				fonts.AddFont("OpenSans-Semibold.ttf", "OpenSansSemibold");
			});

#if DEBUG
		builder.Logging.AddDebug();
#endif
		builder.Services.AddSingleton<ApiClient>();
		builder.Services.AddTransient<AppShell>();
		builder.Services.AddTransient<ProfessionalPage>();
		builder.Services.AddTransient<MainPage>();
		builder.Services.AddTransient<HomePage>();
		builder.Services.AddTransient<MessagesPage>();
		builder.Services.AddTransient<DirectoryPage>();
		builder.Services.AddTransient<ProfilePage>();
		builder.Services.AddTransient<ForumPage>();
		builder.Services.AddTransient<AssistantPage>();

		return builder.Build();
	}
}
