namespace TrackEngineering;

public class Language
{
    public bool English
    {
        get; set;
    }
    public string T(string ru, string en) => English ? en : ru;
    public string WheelName(int i) => T(new[] { "Опорный каток", "Ведущее колесо", "Направляющее", "Поддерживающий" }[i], new[] { "Road wheel", "Drive wheel", "Idler", "Return roller" }[i]);
}
