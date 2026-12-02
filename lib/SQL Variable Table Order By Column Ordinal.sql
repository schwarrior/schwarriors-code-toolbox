declare @t table (
	id int not null identity primary key, 
	attriba int not null, 
	attribb int not null
);

insert @t(attriba, attribb) values 
(100,10),
(90,9),
(80,11);

select * from @t
order by 2;

select * from @t
order by 3;
