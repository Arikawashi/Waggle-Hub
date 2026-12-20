// About page view. The Developer Edition adds its planning sections here; the Public Edition is built without them.
// Copyright (C) Arikawashi. GPL-3.0.
namespace WaggleHub.Views {
    public partial class AboutView : System.Windows.Controls.UserControl {
        public AboutView() {
            InitializeComponent();
#if !PUBLIC
            DevRows.Content = new Developer.AboutDeveloperRows();
            DevSections.Content = new Developer.AboutDeveloperSections();
#endif
        }
    }
}
