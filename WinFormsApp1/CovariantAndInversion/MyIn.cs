using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace WinFormsApp1.CovariantAndInversion
{
    public class MyIn<T> : IMyIn<T> where T : Person
    {
        public void FromPerson(T t)
        {
            t.Name = t.Name + "这里是逆变";
            t.Age += 11;
            MessageBox.Show($"名字：{t.Name}，年龄：{t.Age}");
        }
    }
}
