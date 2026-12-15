using ConfigMind.App.Navigation;
using ConfigMind.Application.Diagnostics;

namespace ConfigMind.App.ViewModels;

public sealed class DashboardViewModel(ISystemEnvironment environment) : PageViewModel
{
    public override string Title => "Обзор";

    public string ApplicationVersion => environment.ApplicationVersion;

    /// <summary>MVP roadmap from the Master Plan, so the first screen says honestly what works today.</summary>
    public IReadOnlyList<RoadmapItem> Roadmap { get; } =
    [
        new("Каркас приложения, журнал, диагностика", RoadmapStatus.Done),
        new("Поиск игр Steam", RoadmapStatus.Done),
        new("Ручное добавление игр и сохранение библиотеки", RoadmapStatus.Done),
        new("Поиск конфигурационных файлов", RoadmapStatus.Done),
        new("Движок конфигураций: INI, CFG, TXT и properties без потери форматирования", RoadmapStatus.Done),
        new("Формат JSON (с комментариями JSONC)", RoadmapStatus.Done),
        new("Формат XML", RoadmapStatus.Done),
        new("Формат TOML", RoadmapStatus.Planned),
        new("Стандартный и расширенный редакторы с diff", RoadmapStatus.Planned),
        new("Резервные копии, применение и откат", RoadmapStatus.Planned),
        new("Профили настроек", RoadmapStatus.Planned),
        new("AI-ассистент (локальный и облачный)", RoadmapStatus.Planned),
        new("Performance Lab и Frame Generation Lab", RoadmapStatus.Planned),
    ];
}

public enum RoadmapStatus
{
    Planned,
    Done,
}

public sealed record RoadmapItem(string Title, RoadmapStatus Status)
{
    // Status is shown as text as well as colour: colour must never be the only carrier of status.
    public string StatusText => Status == RoadmapStatus.Done ? "Готово" : "Запланировано";
}
