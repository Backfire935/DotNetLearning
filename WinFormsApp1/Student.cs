using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace WinFormsApp1
{
    public class Student : Person
    {
        public Student()
        {
            Age = 0;
            Name = "";
        }

        public Student(string name, int age)
        {
            Age = age;
            Name = name;
        }

        public void TestReflectionTest1(string content)
        {
            MessageBox.Show(content);
        }

        public void TestReflectionTest1()
        {
            MessageBox.Show("TestReflectionTest1的重载");
        }
    }
}
