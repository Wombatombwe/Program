using Microsoft.Extensions.DependencyInjection;

namespace ConfigMind.App.Navigation;

/// <summary>Creates page ViewModels through DI so pages get their dependencies injected.</summary>
public sealed class NavigationService(IServiceProvider services)
{
    public PageViewModel Create(Type pageType)
    {
        ArgumentNullException.ThrowIfNull(pageType);
        if (!typeof(PageViewModel).IsAssignableFrom(pageType))
        {
            throw new ArgumentException($"{pageType.Name} is not a page.", nameof(pageType));
        }

        var page = (PageViewModel)services.GetRequiredService(pageType);
        page.OnNavigatedTo();
        return page;
    }
}
