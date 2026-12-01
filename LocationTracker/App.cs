namespace LocationTracker;

public sealed class App(LocationHistory history, LocationRecorder recorder) : Application
{
    protected override Window CreateWindow(IActivationState? activationState)
    {
        var page = new MainPage(history, recorder);
        var window = new Window(page);

        // The foreground recording session never resumes without a new tap.
        window.Stopped += (_, _) => page.StopRecording();
        window.Destroying += (_, _) => page.StopRecording();
        return window;
    }
}
