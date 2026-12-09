using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;


namespace VirtualMachine
{
    public partial class CreateFileWindow : Window
    {
        private string createFileText = string.Empty;
        public CreateFileWindow()
        {
            InitializeComponent();

            this.Background = ( Brush )new BrushConverter().ConvertFrom( "#04181F" );
            this.textBlock.Foreground = ( Brush )new BrushConverter().ConvertFrom( "#B5C9D4" );
            this.textBox.Background = ( Brush )new BrushConverter().ConvertFrom( "#B5C9D4" );
        }

        private void OnTextChanged( object sender, TextChangedEventArgs e )
        {
            createFileText = ( sender as TextBox ).Text;
        }

        private void OnCreate( object sender, RoutedEventArgs e )
        {
            string name = createFileText.TrimStart();
            if ( string.IsNullOrWhiteSpace( name ) ) return;
            try
            {
                if ( !FileSystem.CreateFile( name ) )
                    throw new InvalidOperationException( "Unable to create file: " + name );
                FileSystem.UpdateFileTable();
                Close();
            }
            catch ( Exception ex ) { MessageBox.Show( ex.Message, "Filesystem error" ); }
        }
    }
}
