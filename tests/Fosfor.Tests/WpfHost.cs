using System;
using System.Threading;
using System.Windows.Threading;

namespace Common.Tests
{
    /// <summary>Pencereleri test sürecinin içinde açan tek arayüz iş parçacığı.</summary>
    public static class WpfHost
    {
        private static readonly Lazy<Dispatcher> Ui = new Lazy<Dispatcher>(() =>
        {
            Dispatcher? dispatcher = null;
            Exception? failure = null;
            using var ready = new ManualResetEventSlim();
            var thread = new Thread(() =>
            {
                try
                {
                    // Fosfor.App değil: onu oluşturmak bile gerçek açılışı (ayarlar, kısayollar, tepsi) başlatır.
                    System.Windows.Application.ResourceAssembly ??= typeof(Fosfor.App).Assembly;
                    var app = new System.Windows.Application { ShutdownMode = System.Windows.ShutdownMode.OnExplicitShutdown };
                    app.Resources.MergedDictionaries.Add(new System.Windows.ResourceDictionary
                        { Source = new Uri("pack://application:,,,/Fosfor;component/common/styles.xaml") });
                    Theme.Start("#D9F443", "#587300", "#1A1F05", "#FFFFFF", true);
                    dispatcher = Dispatcher.CurrentDispatcher;
                }
                catch (Exception e) { failure = e; }
                ready.Set();
                if (failure == null) Dispatcher.Run();
            }) { IsBackground = true };
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            ready.Wait();
            return dispatcher ?? throw new InvalidOperationException("Arayüz açılamadı", failure);
        });

        public static void Do(Action work) => Ui.Value.Invoke(work);
        public static T Do<T>(Func<T> work) => Ui.Value.Invoke(work);

        /// <summary>Bekleyen çizimler ve zamanlayıcılar işlensin.</summary>
        public static void Settle(int ms = 0)
        {
            if (ms > 0) Thread.Sleep(ms);
            Ui.Value.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
        }
    }
}
