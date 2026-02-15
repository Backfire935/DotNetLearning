using System.Reflection;
using WinFormsApp1.CovariantAndInversion;
using WinFormsApp1.Delegate;
using WinFormsApp1.Reflection;
using static System.Net.Mime.MediaTypeNames;

namespace WinFormsApp1
{
    public delegate int DelegateTest(int a, int b);

    public partial class Form1 : Form
    {

        DelegateTest delegateTest;
        public Form1()
        {
            InitializeComponent();
            setComboBoxItem();
        }

        private void button1_Click(object sender, EventArgs e)
        {
            try
            {
                CustomList<int> a1 = new CustomList<int>(5);
                a1.push(3);
                a1.push(4);
                a1.push(55);
                a1.push(22);
                a1.push(6);
                a1.push(18);

                int temp = a1.pop();
                temp = a1.pop();
                temp = a1.pop();
                temp = a1.pop();
                temp = a1.pop();
                temp = a1.pop();
            }
            catch (Exception)
            {
                throw;
            }

        }

        //逆变
        private void button2_Click(object sender, EventArgs e)
        {
            Student test = new Student("nibian", 15);
            IMyIn<Person> myIn = new MyIn<Person>();
            myIn.FromPerson(test);
        }

        //协变
        private void button3_Click(object sender, EventArgs e)
        {
            Person test = null;
            IMyOut<Person> myOut = new MyOut<Student>(new Student("xiebian", 33));
            test = myOut.ToPerson();
            MessageBox.Show($"名字：{test.Name}，年龄：{test.Age}");
        }

        //绑定委托
        private void button5_Click(object sender, EventArgs e)
        {
            CustomDelegateTest customDelegateTest = new CustomDelegateTest();
            delegateTest = customDelegateTest.Add;
            MessageBox.Show("绑定委托成功");
        }

        //触发委托
        private void button4_Click(object sender, EventArgs e)
        {
            int a = delegateTest.Invoke(6, 9);
            MessageBox.Show($"结果是：{a}");
        }

        private void button6_Click(object sender, EventArgs e)
        {

            delegateForm delegateForm1 = new delegateForm(tempText => label1.Text = tempText);
            /*delegateForm delegateForm1 = new delegateForm(delegate (string text)
           {
               label1.Text = text;
           });*/
            delegateForm1.Show();
        }

        private event Action<string> myEvent;
        //事件
        private void button7_Click(object sender, EventArgs e)
        {
            Action<string> setLabel2Text = (text) => label2.Text = text;
            myEvent += setLabel2Text;
            delegateForm delegateForm = new delegateForm(myEvent);
            delegateForm.Show();
        }

        private void button8_Click(object sender, EventArgs e)
        {
            var student = new Student("Ace", 1);
            Type tStudent = typeof(Student);
            var props = tStudent.GetProperties();
            foreach (var prop in props)
            {
                MessageBox.Show($"属性名：{prop.Name}，属性类型：{prop.PropertyType}");
            }
            var props1 = tStudent.GetMethods();
            foreach (var prop1 in props)
            {
                MessageBox.Show($"方法名：{prop1.Name}");
            }
        }

        private void setComboBoxItem()
        {
            Type tStudent = typeof(Student);
            var props = tStudent.GetProperties();
            foreach (var prop in props)
            {
                comboBox1.Items.Add(prop.Name);
            }
            if (comboBox1.Items.Count > 0)
            {
                comboBox1.SelectedIndex = 0;
            }
        }

        private void button9_Click(object sender, EventArgs e)
        {
            try
            {
                var propName = comboBox1.SelectedItem;
                var student = new Student("test111", 1);
                //反射
                Type tStudent = typeof(Student);
                var props = tStudent.GetProperties();
                /*foreach (var prop in props)
                {
                    if (prop.Name == propName.ToString())
                    {
                        var value = prop.GetValue(student);
                        MessageBox.Show($"属性名：{prop.Name}，属性值：{value}");
                    }
                }*/
                foreach (var prop in props)
                {
                    if (prop.Name == propName.ToString())
                    {
                        var a = Convert.ChangeType(textBox1.Text, prop.PropertyType);//自适应类型
                        prop.SetValue(student, a);
                        var value = prop.GetValue(student);
                        MessageBox.Show($"属性名：{prop.Name}，属性值：{value}");
                    }
                }
            }
            catch (Exception)
            {
                MessageBox.Show("类型不匹配");
            }
        }

        private void button10_Click(object sender, EventArgs e)
        {
            Student student = new Student("Ace", 18);
            Type tStudent = typeof(Student);
            /* var methods = tStudent.GetMethods();
             foreach (var method in methods)
             {
                 if (method.Name == "TestReflectionTest1")
                 {
                     //method.Invoke(student, ["just dance"]);
                     method.Invoke(student , null);
                 }
             }*/
            //var method = tStudent.GetMethod("TestReflectionTest1", []); //获取无参方法
            var method = tStudent.GetMethod("TestReflectionTest1", [typeof(string)]);

            method.Invoke(student, ["ssda"]);

        }

        private void button11_Click(object sender, EventArgs e)
        {
            ReflectionDAL<Student> reflectionDAL = new ReflectionDAL<Student>();
            reflectionDAL.GetList();
        }

        private void button12_Click(object sender, EventArgs e)
        {
            
            //var ass = Assembly.Load("WinFormsApp1");
            var ass = Assembly.Load("WinFormsLibrary1");
            var types = ass.GetTypes();
            foreach(var type in types)
            {
                if(type.Name == "Class1")
                {
                    var ins = Activator.CreateInstance(type);
                    int result = (int)type.GetMethod("Foo").Invoke(ins,null);
                    MessageBox.Show("Assembly Load result is " + result.ToString() );
                }
            }
        }
    }
}
