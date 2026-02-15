using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace WinFormsApp1.Delegate
{
    public delegate void textDelegate(string tempText); 

    public partial class delegateForm : Form
    {
        private  Action<string> _action;
        public delegateForm(Action<string> action)
        {
            InitializeComponent();
            this._action = action;
        }
        public delegateForm()
        {
            InitializeComponent();
        }


        private void button1_Click(object sender, EventArgs e)
        {
            _action.Invoke(textBox1.Text);
        }
    }
}
