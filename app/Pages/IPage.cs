namespace McServerManager.App.Pages;

internal interface IPage
{
    string Title { get; }

    /// <summary>La página pasa a verse: se suscribe y se pone al día.</summary>
    void Show();

    /// <summary>La página deja de verse: se da de baja.</summary>
    void Hide();
}
