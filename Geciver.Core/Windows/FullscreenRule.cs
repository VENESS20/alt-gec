namespace Geciver.Core.Windows;

public static class FullscreenRule
{
    /// <summary>
    /// Pencere monitörü tümüyle kaplıyorsa tam ekrandır. Başlık çubuklu, ekranı kaplamış (maximized) pencere tam ekran DEĞİLDİR:
    /// görev çubuğu olmayan ikinci monitörde veya görev çubuğu otomatik gizliyken o da tüm monitörü kaplar.
    /// </summary>
    public static bool IsFullscreen(bool coversMonitor, bool isMaximized, bool hasCaption) =>
        coversMonitor && !(isMaximized && hasCaption);
}
